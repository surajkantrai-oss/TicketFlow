using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TicketTracker.Tests;

public sealed class HealthEndpointTests : IClassFixture<TicketTrackerWebApplicationFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(TicketTrackerWebApplicationFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task GetHealth_ReturnsHealthyResponse()
    {
        using var response = await _client.GetAsync("/health", CancellationToken.None);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>(CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("healthy", body.Status);
        Assert.Equal("TicketTracker.Api", body.Service);
    }

    private sealed record HealthResponse(string Status, string Service, DateTimeOffset Timestamp);

    [Fact]
    public async Task OpenApiShowsBearerOnlyForProtectedOperations()
    {
        var doc = await _client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var scheme = doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        var paths = doc.GetProperty("paths");
        foreach (var (path, method) in new[]
        {
            ("/api/tickets", "post"), ("/api/tickets/{id}", "put"),
            ("/api/tickets/{id}", "delete"), ("/api/auth/me", "get")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            Assert.True(operation.GetProperty("security")[0].TryGetProperty("Bearer", out _));
            Assert.True(operation.GetProperty("responses").TryGetProperty("401", out _));
        }
        Assert.False(paths.GetProperty("/api/tickets").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }
}

public sealed class TicketTrackerWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        TestAuthentication.Configure(builder);
    }
}
