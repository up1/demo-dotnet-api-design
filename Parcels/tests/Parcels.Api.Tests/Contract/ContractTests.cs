using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Json.Schema;
using Microsoft.AspNetCore.Routing;
using Parcels.Api.Tests.Support;
using YamlDotNet.Serialization;

namespace Parcels.Api.Tests.Contract;

[Collection(DatabaseCollection.Name)]
public class ContractTests(PostgresFixture database) : IDisposable
{
    private static readonly JsonNode Spec = LoadSpec();

    private readonly ApiFactory _factory = new(database.ConnectionString);

    public void Dispose() => _factory.Dispose();

    private static JsonNode LoadSpec()
    {
        var yaml = new DeserializerBuilder()
            .WithAttemptingUnquotedStringTypeDeserialization()
            .Build()
            .Deserialize<object>(File.ReadAllText(RepoFile.Find("api/openapi.yaml")));
        var json = new SerializerBuilder().JsonCompatible().Build().Serialize(yaml);
        return JsonNode.Parse(json)!;
    }

    private static bool Matches(string schemaName, JsonNode? instance)
    {
        var document = new JsonObject
        {
            ["$ref"] = $"#/components/schemas/{schemaName}",
            ["components"] = Spec["components"]!.DeepClone(),
        };
        return JsonSchema.FromText(document.ToJsonString()).Evaluate(instance).IsValid;
    }

    [Fact]
    public void Spec_lists_exactly_the_routes_the_api_exposes()
    {
        var documented = Spec["paths"]!.AsObject()
            .SelectMany(path => path.Value!.AsObject().Select(op => $"{op.Key.ToUpperInvariant()} {path.Key}"));
        var exposed = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                .Select(method => $"{method} /{e.RoutePattern.RawText!.TrimStart('/')}"));

        exposed.Should().BeEquivalentTo(documented);
    }

    [Fact]
    public async Task Success_response_matches_the_schema()
    {
        await database.ResetAsync(TestData.Parcel("1"), TestData.Parcel("2", geom: null));

        var response = await _factory.CreateUserClient().PostJsonAsync(TestData.ValidBody);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        body!["items"]!.AsArray().Should().HaveCount(2);
        Matches("SearchResponse", body).Should().BeTrue();
    }

    [Theory]
    [InlineData(TestData.ValidBody, "application/json", true, HttpStatusCode.BadRequest)]
    [InlineData("{}", "application/json", true, HttpStatusCode.BadRequest)]
    [InlineData("{}", "text/plain", true, HttpStatusCode.UnsupportedMediaType)]
    [InlineData("{}", "application/json", false, HttpStatusCode.Unauthorized)]
    public async Task Error_responses_match_the_schema(
        string body, string contentType, bool signedIn, HttpStatusCode expected)
    {
        var client = signedIn ? _factory.CreateUserClient() : _factory.CreateClient();
        // The first case sends a valid body with an unknown property.
        if (body == TestData.ValidBody)
        {
            body = body.Insert(1, "\"unknown\":1,");
        }

        var response = await client.PostJsonAsync(body, contentType);

        response.StatusCode.Should().Be(expected);
        Spec["paths"]!["/api/parcels/search"]!["post"]!["responses"]!
            [((int)expected).ToString()].Should().NotBeNull();
        Matches("Problem", JsonNode.Parse(await response.Content.ReadAsStringAsync())).Should().BeTrue();
    }

    public static TheoryData<string> RequestSamples()
    {
        const string criteria = "\"queryParams\":{\"parcel_no\":\"1\",\"cadastremap_no\":\"M\"}";
        const string fields = "\"fields_to_return\":[\"ownername\"]";
        var data = new TheoryData<string>
        {
            $"{{{criteria},{fields}}}",
            $"{{\"page\":10000,\"pageSize\":100,{criteria},{fields}}}",
            $"{{\"page\":1.0,{criteria},{fields}}}",
            $"{{\"page\":0,{criteria},{fields}}}",
            $"{{\"page\":10001,{criteria},{fields}}}",
            $"{{\"pageSize\":101,{criteria},{fields}}}",
            $"{{\"page\":null,{criteria},{fields}}}",
            $"{{{criteria}}}",
            $"{{{fields}}}",
            $"{{{criteria},\"fields_to_return\":[]}}",
            $"{{{criteria},\"fields_to_return\":[\"gid\"]}}",
            $"{{{criteria},\"fields_to_return\":[\"ownername\",\"ownername\"]}}",
            $"{{{criteria},{fields},\"x\":1}}",
        };
        foreach (var value in new[]
                 {
                     "a", " a ", "ไทย 12/3", new string('x', 50), string.Concat(Enumerable.Repeat("😀", 50)),
                     "", " ", "\u00a0", new string('x', 51), "a\nb", "a\n", "a\u0000", "a\u007f",
                 })
        {
            data.Add($"{{\"queryParams\":{{\"parcel_no\":{JsonSerializer.Serialize(value)},"
                + $"\"cadastremap_no\":\"M\"}},{fields}}}");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(RequestSamples))]
    public async Task Server_accepts_exactly_what_the_request_schema_allows(string body)
    {
        var response = await _factory.CreateUserClient().PostJsonAsync(body);

        var expected = Matches("SearchRequest", JsonNode.Parse(body))
            ? HttpStatusCode.OK
            : HttpStatusCode.BadRequest;
        response.StatusCode.Should().Be(expected);
    }
}
