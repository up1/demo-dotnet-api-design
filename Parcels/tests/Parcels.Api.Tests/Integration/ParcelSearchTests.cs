using System.Net;
using System.Text.Json;
using FluentAssertions;
using Parcels.Api.Features.ParcelSearch.Models;
using Parcels.Api.Features.ParcelSearch.Repositories;
using Parcels.Api.Tests.Support;

namespace Parcels.Api.Tests.Integration;

[Collection(DatabaseCollection.Name)]
public class ParcelSearchTests(PostgresFixture database) : IDisposable
{
    private readonly ApiFactory _factory = new(database.ConnectionString);

    public void Dispose() => _factory.Dispose();

    private async Task<JsonElement> SearchAsync(string body)
    {
        var response = await _factory.CreateUserClient().PostJsonAsync(body);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.ReadJsonAsync();
    }

    private static string Body(string paging = "", string parcelNo = "1001", string mapNo = "M-1") =>
        $$"""
        { {{paging}} "queryParams":{"parcel_no":{{JsonSerializer.Serialize(parcelNo)}},
           "cadastremap_no":{{JsonSerializer.Serialize(mapNo)}}},"fields_to_return":["parcel_info"]}
        """;

    [Fact]
    public async Task Returns_the_documented_shape_with_mapped_columns()
    {
        await database.ResetAsync(TestData.Parcel("1"));

        var json = await SearchAsync(TestData.ValidBody);

        JsonSerializer.Serialize(json).Should().Be(
            """{"page":1,"pageSize":20,"searchCriteria":{"parcel_no":"1001","cadastremap_no":"M-1"},"items":[{"cadastremapno":"M-1","ownername":"Owner 1","location":{"lat":"13.5","lng":"100.5"},"parcel_info":{"area":"1-0-0","district":"District 1","no":"1001"}}]}""");
    }

    [Fact]
    public async Task Requires_both_criteria_to_match_exactly()
    {
        await database.ResetAsync(
            TestData.Parcel("1", "AB1", "M-1"),
            TestData.Parcel("2", "AB1", "M-2"),
            TestData.Parcel("3", "AB10", "M-1"));

        (await SearchAsync(Body(parcelNo: "AB1"))).GetProperty("items").GetArrayLength().Should().Be(1);
        (await SearchAsync(Body(parcelNo: "ab1"))).GetProperty("items").GetArrayLength().Should().Be(0);
        (await SearchAsync(Body(parcelNo: "AB"))).GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Theory]
    [InlineData("' OR '1'='1")]
    [InlineData("%")]
    public async Task Treats_criteria_as_plain_values(string value)
    {
        await database.ResetAsync(TestData.Parcel("1"));

        var json = await SearchAsync(Body(parcelNo: value, mapNo: value));

        json.GetProperty("items").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Pages_in_a_stable_order()
    {
        await database.ResetAsync(new[] { "3", "1", "2" }
            .Select(gid => TestData.Parcel(gid)).ToArray());
        const string fields = """
            "queryParams":{"parcel_no":"1001","cadastremap_no":"M-1"},"fields_to_return":["ownername"]
            """;

        async Task<string?[]> Owners(int page)
        {
            var json = await SearchAsync($$"""{"page":{{page}},"pageSize":2,{{fields}}}""");
            return json.GetProperty("items").EnumerateArray()
                .Select(i => i.GetProperty("ownername").GetString()).ToArray();
        }

        (await Owners(1)).Should().Equal("Owner 1", "Owner 2");
        (await Owners(2)).Should().Equal("Owner 3");
        (await Owners(3)).Should().BeEmpty();
    }

    [Fact]
    public async Task Keeps_requested_fields_that_have_no_value()
    {
        var parcel = TestData.Parcel("1", geom: null);
        parcel.OwnerCheck = null;
        parcel.District = null;
        await database.ResetAsync(parcel);

        var item = (await SearchAsync(TestData.ValidBody)).GetProperty("items")[0];

        item.GetProperty("ownername").ValueKind.Should().Be(JsonValueKind.Null);
        item.GetProperty("location").ValueKind.Should().Be(JsonValueKind.Null);
        item.GetProperty("parcel_info").GetProperty("district").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Accepts_whole_numbers_written_with_a_decimal_point()
    {
        await database.ResetAsync();

        var json = await SearchAsync(Body("\"page\":2.0,\"pageSize\":5.0,"));

        json.GetProperty("page").GetInt32().Should().Be(2);
        json.GetProperty("pageSize").GetInt32().Should().Be(5);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"queryParams":null,"fields_to_return":["ownername"]}""")]
    [InlineData("""{"queryParams":{"parcel_no":"1"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"queryParams":{"parcel_no":1,"cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"queryParams":{"parcel_no":"\uD800","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"queryParams":{"parcel_no":"a\u0000","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"page":"1","queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"page":null,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"page":1.5,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"page":99999999999,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"extra":1,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"Page":1,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    [InlineData("""{"page":1,"page":2,"queryParams":{"parcel_no":"1","cadastremap_no":"M"},"fields_to_return":["ownername"]}""")]
    public async Task Rejects_invalid_bodies_without_leaking_internals(string body)
    {
        var response = await _factory.CreateUserClient().PostJsonAsync(body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var text = await response.Content.ReadAsStringAsync();
        text.Should().Contain("\"code\":\"VALIDATION_ERROR\"")
            .And.NotContain("System.").And.NotContain("Parcels.Api");
    }

    [Fact]
    public async Task Reports_errors_by_wire_name()
    {
        var response = await _factory.CreateUserClient().PostJsonAsync(
            """{"queryParams":{"parcel_no":"","cadastremap_no":""},"fields_to_return":[]}""");

        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.EnumerateObject().Select(e => e.Name).Should().BeEquivalentTo(
            "queryParams.parcel_no", "queryParams.cadastremap_no", "fields_to_return");
    }

    [Fact]
    public async Task Rejects_other_content_types()
    {
        var response = await _factory.CreateUserClient().PostJsonAsync(TestData.ValidBody, "text/plain");

        response.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        (await response.ReadJsonAsync()).GetProperty("code").GetString().Should().Be("UNSUPPORTED_MEDIA_TYPE");
    }

    [Fact]
    public async Task Hides_details_when_the_database_is_unreachable()
    {
        using var factory = new ApiFactory("Host=127.0.0.1;Port=1;Username=u;Password=secret-value;Timeout=2");

        var response = await factory.CreateUserClient().PostJsonAsync(TestData.ValidBody);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().Contain("INTERNAL_ERROR").And.NotContain("Npgsql").And.NotContain("127.0.0.1");
    }

    [Fact]
    public async Task Times_out_slow_searches()
    {
        using var factory = new ApiFactory(
            database.ConnectionString,
            new() { ["RequestTimeoutSeconds"] = "0.2" },
            services => services.AddScoped<IParcelRepository, SlowRepository>());

        var response = await factory.CreateUserClient().PostJsonAsync(TestData.ValidBody);

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        (await response.ReadJsonAsync()).GetProperty("code").GetString().Should().Be("TIMEOUT");
    }

    private sealed class SlowRepository : IParcelRepository
    {
        public async Task<IReadOnlyList<Parcel>> SearchAsync(
            string parcelNo, string cadastremapNo, int skip, int take, CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return [];
        }
    }
}
