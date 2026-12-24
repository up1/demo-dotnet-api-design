using System.Net;
using System.Net.Http.Headers;
using System.Text;
using FluentAssertions;
using Parcels.Api.Tests.Support;

namespace Parcels.Api.Tests.Security;

[Collection(DatabaseCollection.Name)]
public class SecurityTests(PostgresFixture database) : IDisposable
{
    private readonly ApiFactory _factory = new(database.ConnectionString);

    public void Dispose() => _factory.Dispose();

    private async Task AssertUnauthorizedAsync(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await client.PostJsonAsync(TestData.ValidBody);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().Be("Bearer");
        (await response.ReadJsonAsync()).GetProperty("code").GetString().Should().Be("UNAUTHORIZED");
    }

    [Fact]
    public Task Refuses_requests_without_a_token() => AssertUnauthorizedAsync(null);

    [Fact]
    public Task Refuses_a_malformed_token() => AssertUnauthorizedAsync("not-a-token");

    [Fact]
    public Task Refuses_an_expired_token() =>
        AssertUnauthorizedAsync(ApiFactory.Token(expires: DateTime.UtcNow.AddMinutes(-2)));

    [Fact]
    public Task Refuses_another_issuer() => AssertUnauthorizedAsync(ApiFactory.Token(issuer: "someone-else"));

    [Fact]
    public Task Refuses_another_audience() => AssertUnauthorizedAsync(ApiFactory.Token(audience: "other-api"));

    [Fact]
    public Task Refuses_another_key() => AssertUnauthorizedAsync(ApiFactory.Token(key: new string('k', 64)));

    [Fact]
    public Task Refuses_another_algorithm() =>
        AssertUnauthorizedAsync(ApiFactory.Token(algorithm: "HS384"));

    [Fact]
    public Task Refuses_an_unsigned_token()
    {
        static string Encode(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var exp = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
        var token = Encode("""{"alg":"none"}""") + "."
            + Encode($$"""{"sub":"a","iss":"parcels-auth","aud":"parcels-api","exp":{{exp}}}""") + ".";

        return AssertUnauthorizedAsync(token);
    }

    [Fact]
    public async Task Limits_each_user_separately()
    {
        await database.ResetAsync();
        using var factory = new ApiFactory(
            database.ConnectionString, new() { ["RateLimiting:PermitsPerMinute"] = "2" });
        var first = factory.CreateUserClient("user-a");

        (await first.PostJsonAsync(TestData.ValidBody)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.PostJsonAsync(TestData.ValidBody)).StatusCode.Should().Be(HttpStatusCode.OK);
        var limited = await first.PostJsonAsync(TestData.ValidBody);

        limited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter!.Delta.Should().BePositive();
        (await limited.ReadJsonAsync()).GetProperty("code").GetString().Should().Be("RATE_LIMITED");
        (await factory.CreateUserClient("user-b").PostJsonAsync(TestData.ValidBody))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Limits_anonymous_callers_too()
    {
        using var factory = new ApiFactory(
            database.ConnectionString, new() { ["RateLimiting:PermitsPerMinute"] = "1" });
        var client = factory.CreateClient();

        (await client.PostJsonAsync(TestData.ValidBody)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostJsonAsync(TestData.ValidBody)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Sends_security_headers()
    {
        await database.ResetAsync();

        var response = await _factory.CreateUserClient().PostJsonAsync(TestData.ValidBody);

        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("default-src 'none'");
        response.Headers.Contains("Server").Should().BeFalse();
        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task Sends_hsts_outside_development()
    {
        // HSTS is skipped for localhost, so use another allowed host.
        using var factory = new ApiFactory(database.ConnectionString, new() { ["AllowedHosts"] = "api.example.com" });
        var client = factory.CreateClient();
        client.BaseAddress = new Uri("https://api.example.com");

        var response = await client.GetAsync("/health");

        response.Headers.Contains("Strict-Transport-Security").Should().BeTrue();
    }

    [Fact]
    public async Task Refuses_unknown_host_names()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Host = "attacker.example";

        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/openapi.yaml")]
    [InlineData("/swagger/index.html")]
    public async Task Hides_documentation_outside_development(string path)
    {
        var response = await _factory.CreateUserClient().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public void Refuses_to_start_without_a_strong_signing_key(string key)
    {
        using var factory = new ApiFactory(database.ConnectionString, new() { ["Jwt:SigningKey"] = key });

        var start = () => factory.CreateClient();

        start.Should().Throw<Exception>().WithMessage("*Jwt:SigningKey*");
    }
}
