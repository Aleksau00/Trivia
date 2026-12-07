using System.Security.Claims;
using DailyTrivia.Api.Common;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Api.Features.Profile;

public sealed record MeDto(
    Guid Id,
    string DisplayName,
    bool IsGuest,
    string TimeZone,
    IReadOnlyList<int> InterestTopicIds,
    DateOnly LocalDate);

public sealed record UpdateInterestsRequest(IReadOnlyList<int> TopicIds);

public sealed record UpdateTimeZoneRequest(string TimeZone);

public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me").WithTags("Profile").RequireAuthorization();

        group.MapGet("/", GetMe)
            .WithName("GetMe")
            .WithSummary("Returns the signed-in player's profile and current local date.")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPut("/interests", UpdateInterests)
            .WithName("UpdateInterests")
            .WithSummary("Replaces the player's interest topics (PRD FR-T1, FR-T2).")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPut("/time-zone", UpdateTimeZone)
            .WithName("UpdateTimeZone")
            .WithSummary("Changes the player's time zone; allowed once per 24 hours (PRD FR-Z3).")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Results<Ok<MeDto>, ProblemHttpResult>> GetMe(
        ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var user = await db.FindCurrentUserAsync(principal, ct);
        return user is null ? ApiProblems.UnknownUser() : TypedResults.Ok(ToDto(user, time.GetUtcNow()));
    }

    private static async Task<Results<Ok<MeDto>, ValidationProblem, ProblemHttpResult>> UpdateInterests(
        UpdateInterestsRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var user = await db.FindCurrentUserAsync(principal, ct);
        if (user is null)
        {
            return ApiProblems.UnknownUser();
        }

        var requested = (request.TopicIds ?? []).Distinct().Order().ToList();
        var known = await db.Topics.Where(t => t.IsActive && requested.Contains(t.Id)).CountAsync(ct);
        if (requested.Count == 0 || known != requested.Count)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["topicIds"] = ["Pick at least one topic, using ids from /api/topics."],
            });
        }

        user.InterestTopicIds = requested;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ToDto(user, time.GetUtcNow()));
    }

    private static async Task<Results<Ok<MeDto>, ValidationProblem, ProblemHttpResult>> UpdateTimeZone(
        UpdateTimeZoneRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var user = await db.FindCurrentUserAsync(principal, ct);
        if (user is null)
        {
            return ApiProblems.UnknownUser();
        }

        if (!PlayerClock.IsValidTimeZone(request.TimeZone))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["timeZone"] = ["Unknown time zone. Send the device's IANA zone, e.g. 'Europe/Belgrade'."],
            });
        }

        var now = time.GetUtcNow();
        if (request.TimeZone != user.TimeZoneId)
        {
            if (user.TimeZoneChangedAt is { } changedAt && now - changedAt < PlayerClock.TimeZoneChangeCooldown)
            {
                return ApiProblems.Create(
                    StatusCodes.Status409Conflict,
                    "time_zone_change_too_soon",
                    "The time zone can change only once every 24 hours.");
            }

            user.TimeZoneId = request.TimeZone;
            user.TimeZoneChangedAt = now;
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(ToDto(user, now));
    }

    private static MeDto ToDto(User user, DateTimeOffset now) => new(
        user.Id,
        user.DisplayName,
        user.IsGuest,
        user.TimeZoneId,
        user.InterestTopicIds,
        PlayerClock.LocalDate(now, user.TimeZoneId));
}
