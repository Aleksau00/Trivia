using System.Net.Http.Json;
using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Features.Admin;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace DailyTrivia.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real API against a throwaway PostgreSQL container (Testcontainers).
/// Without Docker the integration tests are skipped locally; set REQUIRE_DOCKER=true (as CI does) to make that a failure.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private PostgreSqlContainer? _db;

    public const string AdminEmail = "admin@test.local";

    public const string AdminPassword = "test-admin-password";

    private Task<string>? _adminToken;

    public string? UnavailableReason { get; private set; }

    /// <summary>
    /// An admin access token, fetched once per factory: admin sign-in is rate-limited to 5 attempts a minute.
    /// </summary>
    public Task<string> AdminTokenAsync() => _adminToken ??= SignInAdminAsync();

    /// <summary>
    /// The API's clock, fixed at midday UTC so no test zone (UTC−11 to UTC+14) is near midnight.
    /// Tests move it forward to exercise timers, token expiry and cooldowns.
    /// </summary>
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync()
    {
        try
        {
            // Build() already probes the Docker endpoint, so it must sit inside the try.
            _db = new PostgreSqlBuilder("postgres:18-alpine").Build();
            await _db.StartAsync();
        }
        catch (Exception ex) when (!RequireDocker)
        {
            UnavailableReason = $"Docker is not available, so integration tests are skipped ({ex.GetType().Name}).";
        }
    }

    public void SkipIfUnavailable() => Assert.SkipWhen(UnavailableReason is not null, UnavailableReason ?? string.Empty);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        var db = _db ?? throw new InvalidOperationException("The PostgreSQL container was not started.");
        builder.UseSetting("ConnectionStrings:DailyTrivia", db.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", AdminPassword);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    private async Task<string> SignInAdminAsync()
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/admin/auth/login", new AdminLoginRequest(AdminEmail, AdminPassword), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<AdminTokenDto>(TestContext.Current.CancellationToken);
        return token!.AccessToken;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_db is not null)
        {
            await _db.DisposeAsync();
        }
    }

    private static bool RequireDocker =>
        string.Equals(Environment.GetEnvironmentVariable("REQUIRE_DOCKER"), "true", StringComparison.OrdinalIgnoreCase);
}
