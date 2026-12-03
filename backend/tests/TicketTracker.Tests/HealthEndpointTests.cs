using System.Net;
using System.Net.Http.Json;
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
}

public sealed class TicketTrackerWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");
}
