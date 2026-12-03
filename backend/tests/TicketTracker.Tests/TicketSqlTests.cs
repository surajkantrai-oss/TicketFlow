using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Data;
using TicketTracker.Api.Services;

namespace TicketTracker.Tests;

public sealed class TicketSqlTests(SqlTicketFixture fixture) : IClassFixture<SqlTicketFixture>
{
    [SqlFact]
    public async Task CrudSearchPaginationAndSummaryUseSqlServer()
    {
        using var client = await fixture.CreateSignedInClient();
        await AssertSummary(client, total: 0, open: 0, inProgress: 0, low: 0);
        var first = await Create(client, new { title = "  Printer 100%  ", priority = "low" });
        var second = await Create(client, new { title = "Printer 100A" });
        var third = await Create(client, new { title = "Network outage" });
        var id = Id(first);

        Assert.Equal("Printer 100%", first.GetProperty("title").GetString());
        Assert.Equal("open", first.GetProperty("status").GetString());
        Assert.Equal("low", (await Read(client, id)).GetProperty("priority").GetString());
        Assert.Equal("medium", second.GetProperty("priority").GetString());

        using var update = await client.PutAsJsonAsync($"/api/tickets/{id}", new
        {
            title = "Printer 100%", description = "Assigned",
            status = "in_progress", priority = "low"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("in_progress", updated.GetProperty("status").GetString());
        Assert.Equal(first.GetProperty("created_at").GetString(), updated.GetProperty("created_at").GetString());
        Assert.True(updated.GetProperty("updated_at").GetDateTimeOffset() >= first.GetProperty("updated_at").GetDateTimeOffset());

        var literal = await client.GetFromJsonAsync<JsonElement>("/api/tickets?status=in_progress&search=printer%20100%25");
        Assert.Equal(id, Id(Assert.Single(literal.GetProperty("items").EnumerateArray())));
        var open = await client.GetFromJsonAsync<JsonElement>("/api/tickets?status=open&search=printer");
        Assert.Equal(Id(second), Id(Assert.Single(open.GetProperty("items").EnumerateArray())));
        var page1 = await client.GetFromJsonAsync<JsonElement>("/api/tickets?page_size=1");
        var page2 = await client.GetFromJsonAsync<JsonElement>("/api/tickets?page=2&page_size=1");
        Assert.Equal(3, page1.GetProperty("total_count").GetInt32());
        Assert.Equal(3, page1.GetProperty("total_pages").GetInt32());
        Assert.Equal(Id(third), Id(Assert.Single(page1.GetProperty("items").EnumerateArray())));
        Assert.Equal(Id(second), Id(Assert.Single(page2.GetProperty("items").EnumerateArray())));
        var beyond = await client.GetFromJsonAsync<JsonElement>("/api/tickets?page=2147483647&page_size=100");
        Assert.Empty(beyond.GetProperty("items").EnumerateArray());
        await AssertSummary(client, total: 3, open: 2, inProgress: 1, low: 1);

        using var delete = await client.DeleteAsync($"/api/tickets/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var missing = await client.GetAsync($"/api/tickets/{id}");
        await AssertProblem(missing, 404);
        await AssertSummary(client, total: 2, open: 2, inProgress: 0, low: 0);
    }

    [SqlFact]
    public async Task InvalidInputsAndMissingRecordsReturnProblemDetails()
    {
        using var client = await fixture.CreateSignedInClient();
        foreach (var payload in new[]
        {
            """{"title":"   "}""",
            """{"title":"Test","priority":0}""",
            """{"title":"Test","priority":"urgent"}""",
            JsonSerializer.Serialize(new { title = new string('a', 121) })
        })
        {
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync("/api/tickets", content);
            await AssertProblem(response, 400);
        }

        foreach (var path in new[] { "?page=0", "?page_size=101", "?status=0", "/invalid-uuid" })
        {
            using var response = await client.GetAsync("/api/tickets" + path);
            await AssertProblem(response, 400);
        }

        var missing = $"/api/tickets/{Guid.NewGuid()}";
        using var incomplete = await client.PutAsJsonAsync(missing, new { title = "Partial" });
        await AssertProblem(incomplete, 400);
        using var update = await client.PutAsJsonAsync(missing, new { title = "Valid", status = "closed", priority = "high" });
        await AssertProblem(update, 404);
        using var delete = await client.DeleteAsync(missing);
        await AssertProblem(delete, 404);
    }

    private static async Task<JsonElement> Create(HttpClient client, object request)
    {
        using var response = await client.PostAsJsonAsync("/api/tickets", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"/api/tickets/{Id(ticket)}", response.Headers.Location?.AbsolutePath);
        return ticket;
    }

    private static Task<JsonElement> Read(HttpClient client, Guid id) =>
        client.GetFromJsonAsync<JsonElement>($"/api/tickets/{id}");

    private static Guid Id(JsonElement ticket) => ticket.GetProperty("id").GetGuid();

    private static async Task AssertSummary(HttpClient client, int total, int open, int inProgress, int low)
    {
        var summary = await client.GetFromJsonAsync<JsonElement>("/api/tickets/summary");
        var status = summary.GetProperty("by_status");
        var priority = summary.GetProperty("by_priority");
        Assert.Equal(total, summary.GetProperty("total").GetInt32());
        Assert.Equal(open, status.GetProperty("open").GetInt32());
        Assert.Equal(inProgress, status.GetProperty("in_progress").GetInt32());
        Assert.Equal(0, status.GetProperty("closed").GetInt32());
        Assert.Equal(low, priority.GetProperty("low").GetInt32());
        Assert.Equal(total - low, priority.GetProperty("medium").GetInt32());
        Assert.Equal(0, priority.GetProperty("high").GetInt32());
    }

    private static async Task AssertProblem(HttpResponseMessage response, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.True(problem.TryGetProperty("traceId", out _));
        if (status == 400)
            Assert.True(problem.TryGetProperty("errors", out _));
    }
}

public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlTicketFixture.ConnectionVariable))
            && Environment.GetEnvironmentVariable("TICKETFLOW_REQUIRE_SQL_TESTS") != "1")
            Skip = $"Set {SqlTicketFixture.ConnectionVariable} to run SQL Server integration tests.";
    }
}

public sealed class SqlTicketFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    internal const string ConnectionVariable = "TICKETFLOW_TEST_SQL";
    private readonly string? _connection = CreateIsolatedConnection();
    internal const string DemoEmail = "reviewer@example.test";
    internal static readonly string DemoPassword = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    internal async Task<HttpClient> CreateSignedInClient()
    {
        var client = CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = DemoEmail, password = DemoPassword });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("access_token").GetString());
        return client;
    }

    private static string? CreateIsolatedConnection()
    {
        var source = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(source)
            && Environment.GetEnvironmentVariable("TICKETFLOW_REQUIRE_SQL_TESTS") == "1")
        {
            throw new InvalidOperationException($"{ConnectionVariable} is required for this test run.");
        }

        return string.IsNullOrWhiteSpace(source) ? null : new SqlConnectionStringBuilder(source)
        {
            InitialCatalog = $"TicketFlow_Test_{Guid.NewGuid():N}"
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        TestAuthentication.Configure(builder);
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TicketTracker"] = _connection
            }));
    }

    async Task IAsyncLifetime.InitializeAsync()
    {
        await WithDatabase(db => db.Database.MigrateAsync());
        if (_connection is null) return;
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<UserProvisioning>()
            .CreateAsync(DemoEmail, DemoPassword, "Test Reviewer", CancellationToken.None);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await WithDatabase(db => db.Database.EnsureDeletedAsync());
    }

    private async Task WithDatabase(Func<TicketTrackerDbContext, Task> operation)
    {
        if (_connection is null)
            return;

        var options = new DbContextOptionsBuilder<TicketTrackerDbContext>().UseSqlServer(_connection).Options;
        await using var db = new TicketTrackerDbContext(options);
        await operation(db);
    }
}
