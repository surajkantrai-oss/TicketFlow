using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using TicketTracker.Api.Data;
using TicketTracker.Api.Services;

if (args is ["--healthcheck"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/health");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
    {
        return 1;
    }
}

var migrate = args is ["--migrate"];
var provision = args is ["--provision-demo-user"];
var builder = WebApplication.CreateBuilder(migrate || provision ? [] : args);

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path.Value;
    context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
});
builder.Services.AddScoped<TicketService>();
builder.Services.AddTicketAuthentication();
builder.Services.AddControllers().AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.OperationFilter<BearerOperationFilter>();
});

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("TicketTracker"))
    && !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    throw new InvalidOperationException(
        "ConnectionStrings:TicketTracker must be configured outside Development and Testing.");
}

builder.Services.AddDbContext<TicketTrackerDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IConfiguration>().GetConnectionString("TicketTracker");
    if (!string.IsNullOrWhiteSpace(connectionString))
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("DevelopmentFrontend", policy => policy
        .WithOrigins("http://127.0.0.1:5182", "http://127.0.0.1:4182")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

if (migrate)
{
    await using var migrationApp = app;
    var connectionString = app.Configuration.GetConnectionString("TicketTracker");
    if (string.IsNullOrWhiteSpace(connectionString))
        throw new InvalidOperationException("ConnectionStrings:TicketTracker is required for migrations.");

    await DatabaseMigration.RunAsync(app.Services, connectionString, CancellationToken.None);
    if (app.Configuration["AzureSql:RuntimePassword"] is { } runtimePassword)
        await AzureSqlRuntimeUser.EnsureAsync(connectionString, runtimePassword, CancellationToken.None);
    return 0;
}

if (provision)
{
    await using var provisioningApp = app;
    await using var scope = app.Services.CreateAsyncScope();
    var created = await scope.ServiceProvider.GetRequiredService<UserProvisioning>().CreateAsync(
        app.Configuration["DemoUser:Email"], app.Configuration["DemoUser:Password"],
        app.Configuration["DemoUser:DisplayName"], CancellationToken.None);
    Console.WriteLine(created ? "Demo account created." : "Demo account already exists; credentials unchanged.");
    return 0;
}

// Validate the secret and token settings before opening the HTTP listener.
_ = app.Services.GetRequiredService<TicketJwtSettings>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseCors("DevelopmentFrontend");
}

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.UseSwagger();
    app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.json");
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "TicketTracker.Api",
    timestamp = DateTimeOffset.UtcNow
})).WithName("HealthCheck").WithTags("Health");

await app.RunAsync();
return 0;

static void ConfigureJson(JsonSerializerOptions options)
{
    options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
}

public partial class Program;
