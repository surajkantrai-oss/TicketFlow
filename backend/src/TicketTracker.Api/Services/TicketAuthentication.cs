using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Data;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Services;

public sealed class TicketJwtSettings(IConfiguration configuration)
{
    public string Issuer { get; } = Required(configuration, "Issuer");
    public string Audience { get; } = Required(configuration, "Audience");
    public SymmetricSecurityKey Key { get; } = ReadKey(configuration);
    public int AccessTokenMinutes { get; } = ReadLifetime(configuration);

    private static string Required(IConfiguration configuration, string name) =>
        configuration[$"Jwt:{name}"]?.Trim() is { Length: > 0 } value
            ? value : throw new InvalidOperationException($"Jwt:{name} is required.");

    private static SymmetricSecurityKey ReadKey(IConfiguration configuration)
    {
        try
        {
            var bytes = Convert.FromBase64String(Required(configuration, "SigningKey"));
            if (bytes.Length >= 32) return new SymmetricSecurityKey(bytes);
        }
        catch (FormatException) { }

        throw new InvalidOperationException("Jwt:SigningKey must be Base64 for at least 32 random bytes.");
    }

    private static int ReadLifetime(IConfiguration configuration)
    {
        var value = configuration["Jwt:AccessTokenMinutes"] ?? "30";
        if (int.TryParse(value, out var minutes) && minutes is >= 1 and <= 60) return minutes;
        throw new InvalidOperationException("Jwt:AccessTokenMinutes must be between 1 and 60.");
    }
}

internal static class TicketAuthentication
{
    internal const string LoginPolicy = "login";
    internal const int LoginPermitLimit = 12;
    internal static readonly TimeSpan Skew = TimeSpan.FromSeconds(5);

    public static void AddTicketAuthentication(this IServiceCollection services)
    {
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<UserProvisioning>();
        services.AddSingleton<TicketJwtSettings>();
        services.AddSingleton<DummyCredential>();
        services.AddScoped<LoginService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddAuthorization();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<TicketJwtSettings>((options, settings) =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = settings.Key,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    IgnoreTrailingSlashWhenValidatingAudience = false,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = Skew
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        if (!Guid.TryParse(principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
                            || !Guid.TryParse(principal?.FindFirstValue(JwtRegisteredClaimNames.Jti), out _)
                            || !long.TryParse(principal?.FindFirstValue(JwtRegisteredClaimNames.Iat), out var issued)
                            || issued <= 0 || issued > DateTimeOffset.UtcNow.Add(Skew).ToUnixTimeSeconds())
                        {
                            context.Fail("Invalid token claims.");
                            return;
                        }

                        var db = context.HttpContext.RequestServices.GetRequiredService<TicketTrackerDbContext>();
                        var user = await db.Users.AsNoTracking().Where(user => user.Id == id && user.IsActive)
                            .Select(user => new CurrentUser(user.Id, user.Email, user.DisplayName))
                            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                        if (user is null) context.Fail("Account unavailable.");
                        else context.HttpContext.Items[typeof(CurrentUser)] = user;
                    }
                };
            });

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(LoginPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                // Use the actual connection peer. Never trust a supplied forwarding header.
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = LoginPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retry.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };
        });
    }
}

public sealed class DummyCredential
{
    public User User { get; } = new() { Email = "", NormalizedEmail = "", DisplayName = "", IsActive = false };

    public DummyCredential(Microsoft.Extensions.Options.IOptions<PasswordHasherOptions> options)
    {
        User.PasswordHash = new PasswordHasher<User>(options).HashPassword(
            User, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    }
}

public sealed class LoginService(TicketTrackerDbContext db, IPasswordHasher<User> hasher,
    DummyCredential dummy, TicketJwtSettings settings)
{
    public async Task<LoginResponse?> SignInAsync(LoginRequest request, CancellationToken ct)
    {
        var normalized = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(user => user.NormalizedEmail == normalized, ct);
        var candidate = user is { IsActive: true } ? user : dummy.User;
        var verified = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, request.Password);
        if (user is not { IsActive: true } || verified == PasswordVerificationResult.Failed) return null;

        if (verified == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Compare the old hash atomically so an administrative password change wins.
            var oldHash = user.PasswordHash;
            var newHash = hasher.HashPassword(user, request.Password);
            var now = DateTimeOffset.UtcNow;
            var changed = await db.Users.Where(row => row.Id == user.Id && row.IsActive && row.PasswordHash == oldHash)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.PasswordHash, newHash)
                    .SetProperty(row => row.UpdatedAt, now), ct);
            if (changed == 0) return null;
        }

        var issued = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var expires = issued.AddMinutes(settings.AccessTokenMinutes);
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, issued.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
            ],
            issued.UtcDateTime, expires.UtcDateTime, new SigningCredentials(settings.Key, SecurityAlgorithms.HmacSha256));
        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expires, CurrentUser.From(user));
    }
}
