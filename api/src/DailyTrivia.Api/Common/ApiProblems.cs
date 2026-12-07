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
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        var subject = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(subject, out var id)
            ? id
            : throw new InvalidOperationException("The access token has no valid subject.");
    }

    /// <summary>Loads (and tracks) the signed-in player, or null when the account is gone.</summary>
    public static async Task<User?> FindCurrentUserAsync(this AppDbContext db, ClaimsPrincipal principal, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        return await db.Users.FindAsync([principal.GetUserId()], ct);
    }
}
