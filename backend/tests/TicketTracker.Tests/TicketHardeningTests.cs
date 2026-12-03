using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TicketTracker.Api.Data;
using TicketTracker.Api.Domain;
using Xunit.Abstractions;

namespace TicketTracker.Tests;

public sealed class TicketHardeningTests(SqlTicketFixture fixture) : IClassFixture<SqlTicketFixture>
{
    [SqlFact]
    public async Task WireBoundariesProtectServerOwnedFields()
    {
        using var client = await fixture.CreateSignedInClient();
        foreach (var body in new[] { "{}", """{"title":null}""", """{"title":""}""", """{"title":""" })
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var result = await client.PostAsync("/api/tickets", content);
            await AssertProblem(result, HttpStatusCode.BadRequest);
        }

        using var textContent = new StringContent("Just a title", Encoding.UTF8, "text/plain");
        using var unsupported = await client.PostAsync("/api/tickets", textContent);
        await AssertProblem(unsupported, HttpStatusCode.UnsupportedMediaType);

        var title = new string('é', 120);
        var attemptedId = Guid.NewGuid();
        var attemptedTime = DateTimeOffset.UnixEpoch;
        const string description = "<strong>Plain text</strong>\nSecond line";
        using var create = await client.PostAsJsonAsync("/api/tickets", new
        {
            title, description, id = attemptedId, status = "closed",
            created_at = attemptedTime, updated_at = attemptedTime, unknown = 123
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ticket = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = ticket.GetProperty("id").GetGuid();
        var path = $"/api/tickets/{id}";
        Assert.NotEqual(attemptedId, id);
        Assert.Equal(title, ticket.GetProperty("title").GetString());
        Assert.Equal(description, ticket.GetProperty("description").GetString());
        Assert.Equal("open", ticket.GetProperty("status").GetString());
        Assert.Equal("medium", ticket.GetProperty("priority").GetString());
        var createdAt = ticket.GetProperty("created_at").GetDateTimeOffset();
        Assert.NotEqual(attemptedTime, createdAt);
        Assert.Equal(TimeSpan.Zero, createdAt.Offset);
        Assert.Equal(createdAt, ticket.GetProperty("updated_at").GetDateTimeOffset());

        foreach (var status in new object[] { 1, "waiting" })
        {
            using var bad = await client.PutAsJsonAsync(path, new { title, status, priority = "high" });
            await AssertProblem(bad, HttpStatusCode.BadRequest);
        }
        using var changed = await client.PutAsJsonAsync(path, new
        {
            title, description = "", status = "closed", priority = "high",
            id = attemptedId, created_at = attemptedTime, updated_at = attemptedTime
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var updated = await changed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, updated.GetProperty("id").GetGuid());
        Assert.Equal("", updated.GetProperty("description").GetString());
        Assert.Equal("closed", updated.GetProperty("status").GetString());
        Assert.Equal("high", updated.GetProperty("priority").GetString());
        Assert.Equal(createdAt, updated.GetProperty("created_at").GetDateTimeOffset());
        var updatedAt = updated.GetProperty("updated_at").GetDateTimeOffset();
        Assert.True(updatedAt > createdAt);
        using var unchanged = await client.PutAsJsonAsync(path, new { title, description = "", status = "closed", priority = "high" });
        Assert.Equal(HttpStatusCode.OK, unchanged.StatusCode);
        Assert.Equal(updatedAt, (await unchanged.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("updated_at").GetDateTimeOffset());
        using var deleted = await client.DeleteAsync(path);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var repeated = await client.DeleteAsync(path);
        await AssertProblem(repeated, HttpStatusCode.NotFound);
    }

    [SqlFact]
    public async Task SearchUsesLiteralTextAndSqlCollation()
    {
        using var client = await fixture.CreateSignedInClient();
        const string title = "QA O’Neil's Café [%_]";
        using var actual = await client.PostAsJsonAsync("/api/tickets", new { title });
        using var similar = await client.PostAsJsonAsync("/api/tickets", new { title = "QA O’Neil's Cafe [AB]" });
        Assert.Equal(HttpStatusCode.Created, actual.StatusCode);
        Assert.Equal(HttpStatusCode.Created, similar.StatusCode);
        var empty = await List(client, "?search=");
        var white = await List(client, "?search=%20%20");
        Assert.Equal(empty.GetProperty("total_count").GetInt32(), white.GetProperty("total_count").GetInt32());
        var term = Uri.EscapeDataString("o’neil's café [%_]");
        var match = await List(client, $"?status=open&search={term}&page_size=1");
        Assert.Equal(title, Assert.Single(match.GetProperty("items").EnumerateArray()).GetProperty("title").GetString());
        var none = await List(client, "?search=CAF%C3%89Z");
        Assert.Equal(0, none.GetProperty("total_pages").GetInt32());
        Assert.Empty(none.GetProperty("items").EnumerateArray());
        using var negative = await client.GetAsync("/api/tickets?page=-1");
        await AssertProblem(negative, HttpStatusCode.BadRequest);
        using var overflow = await client.GetAsync("/api/tickets?page=2147483648");
        await AssertProblem(overflow, HttpStatusCode.BadRequest);
    }

    [SqlFact]
    public async Task FreshMigrationEnforcesDatabaseConstraints()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        Assert.StartsWith("TicketFlow_Test_", db.Database.GetDbConnection().Database);
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(2, migrations.Length);
        Assert.Equal("20261203115739_InitialTickets", migrations[0]);
        Assert.EndsWith("_AddUsersForAuthentication", migrations[1]);
        Assert.True(await db.Database.CanConnectAsync());

        async Task<int> Insert(string? title, string status, string priority, Guid? id = null)
        {
            var now = DateTimeOffset.UtcNow;
            return await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO dbo.Tickets (Id, Title, Status, Priority, CreatedAt, UpdatedAt) VALUES ({id ?? Guid.NewGuid()}, {title}, {status}, {priority}, {now}, {now})");
        }

        async Task Reject(string? title, string status, string priority, int errorNumber, Guid? id = null)
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => Insert(title, status, priority, id));
            Assert.Equal(errorNumber, error.Number);
        }

        await Reject("Valid title", "unknown", "low", 547);
        await Reject("Valid title", "open", "unknown", 547);
        await Reject("   ", "open", "low", 547);
        await Reject(null, "open", "low", 515);
        var tooLong = await Assert.ThrowsAsync<SqlException>(() => Insert(new string('a', 121), "open", "low"));
        Assert.Contains(tooLong.Number, new[] { 8152, 2628 });
        var duplicate = Guid.NewGuid();
        Assert.Equal(1, await Insert("Unique key", "open", "low", duplicate));
        await Reject("Duplicate key", "open", "low", 2627, duplicate);
    }

    [SqlFact]
    public async Task DatabaseCommandFailureReturnsGenericProblemDetails()
    {
        const string privateDetail = "Synthetic private database diagnostic";
        using var host = WithProbe(fixture, new SqlProbe { Failure = privateDetail });
        using var client = host.CreateClient();
        using var response = await client.GetAsync("/api/tickets/summary");
        await AssertProblem(response, HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(privateDetail, body);
        Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TicketFlow_Test_", body);
    }

    internal static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> WithProbe(
        SqlTicketFixture fixture, SqlProbe probe) => fixture.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddDbContext<TicketTrackerDbContext>(
            options => options.AddInterceptors(probe))));

    private static Task<JsonElement> List(HttpClient client, string query) =>
        client.GetFromJsonAsync<JsonElement>("/api/tickets" + query);

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.True(body.TryGetProperty("traceId", out _));
    }
}

public sealed class TicketQueryEvidenceTests(SqlTicketFixture fixture, ITestOutputHelper output) : IClassFixture<SqlTicketFixture>
{
    [SqlFact]
    public async Task SqlOrdersTiesAndExecutesBoundedQueries()
    {
        const int dataset = 240;
        var tied = DateTimeOffset.UtcNow;
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        db.Tickets.AddRange(Enumerable.Range(0, dataset).Select(index => new Ticket
        {
            Title = $"Synthetic audit ticket {index:D3}",
            Status = index % 2 == 0 ? TicketStatus.Open : TicketStatus.Closed,
            Priority = (TicketPriority)(index % 3),
            CreatedAt = tied, UpdatedAt = tied
        }));
        await db.SaveChangesAsync();

        var expected = await db.Tickets.AsNoTracking().Where(t => t.Status == TicketStatus.Open)
            .OrderByDescending(t => t.Id).Select(t => t.Id).ToArrayAsync();
        var probe = new SqlProbe();
        using var host = TicketHardeningTests.WithProbe(fixture, probe);
        using var client = host.CreateClient();
        const string filter = "/api/tickets?status=open&search=audit&page_size=20";
        var seen = new List<Guid>();
        for (var page = 1; page <= 6; page++)
        {
            var result = await client.GetFromJsonAsync<JsonElement>(filter + "&page=" + page);
            Assert.Equal(120, result.GetProperty("total_count").GetInt32());
            Assert.Equal(6, result.GetProperty("total_pages").GetInt32());
            seen.AddRange(result.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));
        }
        Assert.Equal(expected, seen);

        var summary = await client.GetFromJsonAsync<JsonElement>("/api/tickets/summary");
        Assert.Equal(dataset, summary.GetProperty("total").GetInt32());
        Assert.Equal(0, summary.GetProperty("by_status").GetProperty("in_progress").GetInt32());
        Assert.Equal(80, summary.GetProperty("by_priority").GetProperty("high").GetInt32());

        Assert.Contains(probe.Commands, c => c.Contains("COUNT(*)") && c.Contains("WHERE") && c.Contains('@'));
        Assert.Contains(probe.Commands, c => c.Contains("OFFSET") && c.Contains("FETCH NEXT") && c.Contains("ORDER BY"));
        Assert.Contains(probe.Commands, c => c.Contains("GROUP BY") && c.Contains("COUNT(*)"));
        foreach (var command in probe.Commands.Distinct())
            output.WriteLine(command);

        await Measure(filter + "&page=3", "filtered page");
        await Measure("/api/tickets/summary", "summary");

        async Task Measure(string path, string label)
        {
            const int requests = 30;
            probe.Commands.Clear();
            var milliseconds = new List<double>(requests);
            for (var i = 0; i < requests; i++)
            {
                var timer = Stopwatch.StartNew();
                using var response = await client.GetAsync(path);
                response.EnsureSuccessStatusCode();
                milliseconds.Add(timer.Elapsed.TotalMilliseconds);
            }
            milliseconds.Sort();
            output.WriteLine($"{label}: rows={dataset}, requests={requests}, SQL commands={probe.Commands.Count}, min={milliseconds[0]:F2} ms, median={(milliseconds[14] + milliseconds[15]) / 2:F2} ms, p95={milliseconds[28]:F2} ms, max={milliseconds[^1]:F2} ms");
        }
    }
}

internal sealed class SqlProbe : DbCommandInterceptor
{
    public List<string> Commands { get; } = [];
    public string? Failure { get; init; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
            throw new InvalidOperationException(Failure);
        Commands.Add(command.CommandText);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
