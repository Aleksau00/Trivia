using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace DailyTrivia.Api.Features.Admin;

public sealed record AdminLoginRequest(string Email, string Password);

public static class AdminAuthEndpoints
{
    /// <summary>Rate-limiter policy that slows down password guessing on the admin sign-in.</summary>
    public const string LoginRateLimit = "admin-login";

    public static IEndpointRouteBuilder MapAdminAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/auth/login", Login)
            .WithTags("Admin")
            .WithName("AdminLogin")
            .WithSummary("Signs in the admin account configured in user secrets and returns a short-lived token.")
            .RequireRateLimiting(LoginRateLimit)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static Results<Ok<AdminTokenDto>, ProblemHttpResult> Login(
        AdminLoginRequest request, IOptions<AdminOptions> admin, TokenService tokens, ILoggerFactory loggers)
    {
        if (!admin.Value.IsConfigured)
        {
            loggers.CreateLogger("DailyTrivia.Api.Admin").LogWarning(
                "Admin sign-in was attempted, but Admin:Email and Admin:Password are not set. Set them with 'dotnet user-secrets'.");
            return ApiProblems.Create(
                StatusCodes.Status503ServiceUnavailable, "admin_not_configured", "No admin account is configured on this server.");
        }

        return admin.Value.Matches(request.Email, request.Password)
            ? TypedResults.Ok(tokens.IssueAdminToken())
            : ApiProblems.Create(StatusCodes.Status401Unauthorized, "invalid_credentials", "The email or password is wrong.");
    }
}
