using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Common;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Api.Features.Auth;

public sealed record CreateGuestRequest(string TimeZone);

public sealed record RefreshRequest(string RefreshToken);

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/guest", CreateGuest)
            .WithName("CreateGuest")
            .WithSummary("Creates a guest account and returns its first tokens (PRD FR-A1).");

        group.MapPost("/refresh", Refresh)
            .WithName("RefreshTokens")
            .WithSummary("Swaps a refresh token for a new token pair; the old refresh token stops working (PRD FR-A6).")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<Results<Ok<AuthTokensDto>, ValidationProblem>> CreateGuest(
        CreateGuestRequest request, AppDbContext db, TokenService tokens, TimeProvider time, CancellationToken ct)
    {
        if (!PlayerClock.IsValidTimeZone(request.TimeZone))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["timeZone"] = ["Unknown time zone. Send the device's IANA zone, e.g. 'Europe/Belgrade'."],
            });
        }

        var now = time.GetUtcNow();
        var user = new User
        {
            Id = Guid.CreateVersion7(now),
            DisplayName = await UniqueDisplayNameAsync(db, ct),
            TimeZoneId = request.TimeZone,
            CreatedAt = now,
        };
        db.Users.Add(user);

        return TypedResults.Ok(await tokens.IssueAsync(user.Id, ct));
    }

    private static async Task<Results<Ok<AuthTokensDto>, ProblemHttpResult>> Refresh(
        RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        var result = string.IsNullOrWhiteSpace(request.RefreshToken) ? null : await tokens.RefreshAsync(request.RefreshToken, ct);
        return result is null
            ? ApiProblems.Create(StatusCodes.Status401Unauthorized, "invalid_refresh_token", "The refresh token is invalid or expired.")
            : TypedResults.Ok(result);
    }

    private static async Task<string> UniqueDisplayNameAsync(AppDbContext db, CancellationToken ct)
    {
        // 20 × 20 × 9,000 combinations, so a free name is almost always found on the first try.
        for (var i = 0; i < 10; i++)
        {
            var name = DisplayNameGenerator.Generate(Random.Shared);
            if (!await db.Users.AnyAsync(u => u.DisplayName == name, ct))
            {
                return name;
            }
        }

        throw new InvalidOperationException("Could not find a free display name.");
    }
}
