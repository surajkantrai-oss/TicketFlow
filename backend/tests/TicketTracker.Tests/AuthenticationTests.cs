using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using TicketTracker.Api.Data;
using TicketTracker.Api.Domain;
using TicketTracker.Api.Services;

namespace TicketTracker.Tests;

internal static class TestAuthentication
{
    internal const string Issuer = "TicketFlow.Tests";
    internal const string Audience = "TicketFlow.Tests.Web";
    internal static readonly byte[] Key = RandomNumberGenerator.GetBytes(64);

    internal static void Configure(IWebHostBuilder builder) => builder.ConfigureAppConfiguration((_, config) =>
        config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = Issuer, ["Jwt:Audience"] = Audience,
            ["Jwt:SigningKey"] = Convert.ToBase64String(Key), ["Jwt:AccessTokenMinutes"] = "30"
        }));
}

public sealed class AuthenticationTests(SqlTicketFixture fixture) : IClassFixture<SqlTicketFixture>
{
    private const string Login = "/api/auth/login";
    private const string Me = "/api/auth/me";

    [SqlFact]
    public async Task LoginUsesNormalizedEmailAndMeReturnsOnlySafeUserFields()
    {
        using var client = fixture.CreateClient();
        using var response = await client.PostAsJsonAsync(Login,
            new { email = SqlTicketFixture.DemoEmail.ToUpperInvariant(), password = SqlTicketFixture.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Bearer", result.GetProperty("token_type").GetString());
        Assert.True(result.GetProperty("expires_at").GetDateTimeOffset() > DateTimeOffset.UtcNow);
        Assert.Equal(4, result.EnumerateObject().Count());
        client.DefaultRequestHeaders.Authorization = new("Bearer", result.GetProperty("access_token").GetString());
        var user = await client.GetFromJsonAsync<JsonElement>(Me);
        Assert.Equal(3, user.EnumerateObject().Count());
        Assert.Equal(SqlTicketFixture.DemoEmail, user.GetProperty("email").GetString());
        Assert.Equal(user.GetProperty("id").GetGuid(), result.GetProperty("user").GetProperty("id").GetGuid());
    }

    [SqlFact]
    public async Task InvalidCredentialsHaveSameResponseAndMalformedInputIsBadRequest()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        var inactive = new User { Email = "inactive@example.test", NormalizedEmail = "INACTIVE@EXAMPLE.TEST",
            DisplayName = "Inactive", IsActive = false, PasswordHash = "unused" };
        db.Users.Add(inactive);
        await db.SaveChangesAsync();
        using var client = fixture.CreateClient();

        foreach (var (email, password) in new[]
        {
            (SqlTicketFixture.DemoEmail, "wrong"), ("unknown@example.test", "wrong"),
            (inactive.Email, SqlTicketFixture.DemoPassword)
        })
        {
            using var response = await client.PostAsJsonAsync(Login, new { email, password });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("Invalid email or password.", problem.GetProperty("title").GetString());
            Assert.False(problem.TryGetProperty("access_token", out _));
        }

        using var invalid = await client.PostAsJsonAsync(Login, new { email = "invalid", password = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [SqlFact]
    public async Task GuestReadsButEveryWriteAndMeRequireAuthentication()
    {
        using var member = await fixture.CreateSignedInClient();
        using var created = await member.PostAsJsonAsync("/api/tickets", new { title = "Authorization test" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var path = created.Headers.Location!.AbsolutePath;
        using var guest = fixture.CreateClient();
        foreach (var read in new[] { "/health", "/api/tickets?search=Authorization", path, "/api/tickets/summary" })
            Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync(read)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync("/api/tickets", new { title = "Guest write" })).StatusCode);
        var update = new { title = "Authorization test", status = "closed", priority = "low" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PutAsJsonAsync(path, update)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.PutAsJsonAsync(path, update)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await member.DeleteAsync(path)).StatusCode);
    }

    [SqlFact]
    public async Task RejectsExpiredWrongIssuerAudienceAlgorithmSignatureAndMissingClaims()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        var id = await db.Users.Where(user => user.Email == SqlTicketFixture.DemoEmail).Select(user => user.Id).SingleAsync();
        using var client = fixture.CreateClient();
        var now = DateTimeOffset.UtcNow;
        var expired = now.AddMinutes(-2);
        foreach (var token in new[]
        {
            Sign(id, now, issuer: "wrong-issuer"),
            Sign(id, now, audience: TestAuthentication.Audience + "/"),
            Sign(id, now, key: RandomNumberGenerator.GetBytes(32)),
            Sign(id, now, algorithm: SecurityAlgorithms.HmacSha384),
            Sign(id, expired, expires: now.AddMinutes(-1)),
            Sign(id, now, includeJti: false)
        })
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/api/tickets/{Guid.NewGuid()}")).StatusCode);
        }
    }

    [SqlFact]
    public async Task DeactivationAndDeletionRejectAlreadyIssuedTokens()
    {
        const string email = "deactivation@example.test";
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        await scope.ServiceProvider.GetRequiredService<UserProvisioning>()
            .CreateAsync(email, SqlTicketFixture.DemoPassword, "Deactivation", CancellationToken.None);
        using var client = fixture.CreateClient();
        using var response = await client.PostAsJsonAsync(Login, new { email, password = SqlTicketFixture.DemoPassword });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("access_token").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Me)).StatusCode);

        var account = db.Users.Where(row => row.Email == email);
        await account.ExecuteUpdateAsync(update => update.SetProperty(row => row.IsActive, false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/tickets", new { title = "Inactive write" })).StatusCode);
        await account.ExecuteDeleteAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
    }

    [SqlFact]
    public async Task ProvisioningIsIdempotentAndSqlEnforcesUniqueNormalizedEmail()
    {
        const string email = "provision@example.test";
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketTrackerDbContext>();
        var provisioning = scope.ServiceProvider.GetRequiredService<UserProvisioning>();
        Assert.True(await provisioning.CreateAsync(email, SqlTicketFixture.DemoPassword, "Initial", CancellationToken.None));
        var row = await db.Users.AsNoTracking().SingleAsync(user => user.Email == email);
        Assert.False(await provisioning.CreateAsync(email.ToUpperInvariant(), SqlTicketFixture.DemoPassword + "x",
            "Changed", CancellationToken.None));
        var unchanged = await db.Users.AsNoTracking().SingleAsync(user => user.Email == email);
        Assert.Equal("Initial", unchanged.DisplayName);
        Assert.Equal(row.PasswordHash, unchanged.PasswordHash);
        Assert.NotEqual(SqlTicketFixture.DemoPassword, row.PasswordHash);

        // Identity V3 records the configured iteration count in its hash header.
        var decoded = Convert.FromBase64String(row.PasswordHash);
        Assert.Equal(1, decoded[0]);
        Assert.Equal(210_000, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(decoded.AsSpan(5, 4)));

        db.Users.Add(new User { Email = email.ToUpperInvariant(), DisplayName = "Duplicate",
            NormalizedEmail = row.NormalizedEmail, PasswordHash = row.PasswordHash });
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(Assert.IsType<SqlException>(failure.InnerException).Number, new[] { 2601, 2627 });
    }

    [SqlFact]
    public async Task RateLimitIgnoresSpoofedForwardedHeaders()
    {
        using var isolatedHost = fixture.WithWebHostBuilder(_ => { });
        using var client = isolatedHost.CreateClient();
        for (var i = 0; i <= TicketAuthentication.LoginPermitLimit; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, Login);
            request.Headers.Add("X-Forwarded-For", $"192.0.2.{i + 1}");
            request.Content = JsonContent.Create(new { email = "invalid" });
            using var response = await client.SendAsync(request);
            Assert.Equal(i == TicketAuthentication.LoginPermitLimit ? HttpStatusCode.TooManyRequests : HttpStatusCode.BadRequest,
                response.StatusCode);
        }
    }

    private static string Sign(Guid id, DateTimeOffset issued, string issuer = TestAuthentication.Issuer,
        string audience = TestAuthentication.Audience, byte[]? key = null, DateTimeOffset? expires = null,
        string algorithm = SecurityAlgorithms.HmacSha256, bool includeJti = true)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, id.ToString()),
            new(JwtRegisteredClaimNames.Iat, issued.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        };
        if (includeJti) claims.Add(new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience, claims,
            issued.UtcDateTime, (expires ?? issued.AddMinutes(10)).UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(key ?? TestAuthentication.Key), algorithm)));
    }
}
