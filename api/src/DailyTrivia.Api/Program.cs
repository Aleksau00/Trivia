using System.Text.Json.Serialization;
using DailyTrivia.Api.Features.Topics;
using DailyTrivia.Infrastructure;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DailyTrivia")
    ?? throw new InvalidOperationException("Connection string 'DailyTrivia' is not configured.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddProblemDetails();

// Strict number handling keeps OpenAPI schemas clean ("integer", not "integer | string") for the generated TS client.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Daily Trivia API";
    document.Info.Version = "v1";
    return Task.CompletedTask;
}));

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
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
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

app.MapHealthChecks("/health");
app.MapTopicEndpoints();

await app.RunAsync();

/// <summary>Entry point; partial so integration tests can reference it via WebApplicationFactory.</summary>
public partial class Program;
