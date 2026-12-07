using System.Text.Json;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Common;
using DailyTrivia.Api.Features.Admin;
using DailyTrivia.Api.Features.Auth;
using DailyTrivia.Api.Features.Daily;
using DailyTrivia.Api.Features.Profile;
using DailyTrivia.Api.Features.Topics;
using DailyTrivia.Infrastructure;
using DailyTrivia.Infrastructure.Persistence;
using DailyTrivia.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DailyTrivia")
    ?? throw new InvalidOperationException("Connection string 'DailyTrivia' is not configured.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddProblemDetails();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddPlayerAuth(builder.Configuration);
builder.Services.AddScoped<GameSettingsProvider>();
builder.Services.AddScoped<DailyComposition>();

// At most 5 admin sign-in attempts per minute from one address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AdminAuthEndpoints.LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// Strict number handling keeps OpenAPI schemas clean ("integer", not "integer | string") for the generated TS client.
// Enums travel as camelCase strings ("easy", "inProgress"), which also become string unions in the TS client.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Daily Trivia API";
        document.Info.Version = "v1";
        return Task.CompletedTask;
    });
    options.AddSchemaTransformer(EnumQuerySchema.Transform);
    options.AddOperationTransformer(EnumQuerySchema.TransformOperation);
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        // Until the Open Trivia DB importer exists, Development gets a small playable question set.
        if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Content:SeedDevQuestions"))
        {
            var added = await DevQuestionSeeder.SeedAsync(db, TimeProvider.System.GetUtcNow());
            if (added > 0 && app.Logger.IsEnabled(LogLevel.Information))
            {
                app.Logger.LogInformation("Seeded {Count} development questions.", added);
            }
        }
    }
    catch (Exception ex) when (ex is Npgsql.NpgsqlException or System.Net.Sockets.SocketException)
    {
        app.Logger.LogCritical(ex,
            "Could not connect to PostgreSQL to apply migrations. Is the database running? Start it with 'docker compose up -d'.");
        throw;
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health");
app.MapAuthEndpoints();
app.MapProfileEndpoints();
app.MapTopicEndpoints();
app.MapDailyEndpoints();
app.MapAdminAuthEndpoints();
app.MapAdminQuestionEndpoints();

await app.RunAsync();

/// <summary>Entry point; partial so integration tests can reference it via WebApplicationFactory.</summary>
public partial class Program;
