using System.Security.Claims;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DailyTrivia.Api.Common;

/// <summary>Problem responses with a stable machine-readable <c>code</c> the app can switch on.</summary>
public static class ApiProblems
{
    public static ProblemHttpResult Create(int statusCode, string code, string title) =>
        TypedResults.Problem(
            title: title,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static ProblemHttpResult UnknownUser() =>
        Create(StatusCodes.Status401Unauthorized, "unknown_user", "The account for this token no longer exists.");
}

public static class CurrentUserExtensions
{
    /// <summary>The player id in the token's subject, or null for a token that is not a player's (e.g. the admin's).</summary>
    public static Guid? FindUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return Guid.TryParse(principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;
    }

    /// <summary>Loads (and tracks) the signed-in player, or null when the account is gone or the token is not a player's.</summary>
    public static async Task<User?> FindCurrentUserAsync(this AppDbContext db, ClaimsPrincipal principal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        return principal.FindUserId() is { } id ? await db.Users.FindAsync([id], ct) : null;
    }
}
