using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace API.Tests;

public class FoundationTests : IClassFixture<ApiFactory>
{
    private const string CorrelationHeader = "X-Correlation-ID";
    private readonly ApiFactory _factory;

    public FoundationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_endpoint_responds_healthy()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Every_response_gets_a_correlation_id()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.True(response.Headers.TryGetValues(CorrelationHeader, out var values));
        Assert.False(string.IsNullOrWhiteSpace(values.Single()));
    }

    [Fact]
    public async Task Incoming_correlation_id_is_echoed_in_header_and_error_body()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/register")
        {
            Content = JsonContent.Create(new { name = "", email = "bad", password = "1", sectionCode = "" })
        };
        request.Headers.Add(CorrelationHeader, "test-trace-123");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("test-trace-123", response.Headers.GetValues(CorrelationHeader).Single());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("test-trace-123", body.GetProperty("correlationId").GetString());
        Assert.Equal("Validation failed", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Unknown_route_is_denied_by_default_and_still_carries_correlation_id()
    {
        var response = await _factory.CreateClient().GetAsync("/does-not-exist");

        // Deny-by-default: anonymous callers can't tell which routes exist.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.Contains(CorrelationHeader));
    }
}

public class ConfigurationTests
{
    [Theory]
    [InlineData("Jwt:SigningKey", "too-short", "Jwt:SigningKey")]
    [InlineData("MongoDb:ConnectionString", "", "MongoDb:ConnectionString")]
    [InlineData("RateLimit:WindowSeconds", "0", "RateLimit:WindowSeconds")]
    public void Invalid_configuration_fails_at_startup_naming_the_key(string key, string value, string expected)
    {
        using var factory = new ApiFactory(new() { [key] = value });

        var ex = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());

        Assert.Contains(expected, ex.Message);
    }
}

public class RateLimitTests
{
    [Fact]
    public async Task Auth_endpoint_returns_429_with_retry_after_when_limit_exceeded()
    {
        using var factory = new ApiFactory(new() { ["RateLimit:AuthPermitLimit"] = "2" });
        var client = factory.CreateClient();
        var invalid = new { name = "", email = "", password = "", sectionCode = "" };   // fails validation, never hits storage

        await client.PostAsJsonAsync("/api/v1/auth/register", invalid);
        await client.PostAsJsonAsync("/api/v1/auth/register", invalid);
        var third = await client.PostAsJsonAsync("/api/v1/auth/register", invalid);

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.Contains("Retry-After"));
    }
}

public class LoginRateLimitTests
{
    [Fact]
    public async Task Login_is_rate_limited_too()
    {
        using var factory = new ApiFactory(new() { ["RateLimit:AuthPermitLimit"] = "3" });
        var client = factory.CreateClient();
        var body = new { email = "nobody@example.com", password = "whatever1" };

        HttpResponseMessage last = null!;
        for (var i = 0; i < 4; i++)
            last = await client.PostAsJsonAsync("/api/v1/auth/login", body);

        Assert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode);
    }
}
