using System.Net;
using System.Net.Http.Json;
using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Features.Auth;
using DailyTrivia.Api.Features.Profile;
using DailyTrivia.Api.Tests.Infrastructure;

namespace DailyTrivia.Api.Tests;

/// <summary>Guest accounts, token refresh and the profile (PRD FR-A1, FR-A6, FR-T1, FR-Z3).</summary>
public class AuthAndProfileTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Player_endpoints_require_a_token()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/daily/today", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_guest_gets_a_generated_name_and_their_local_date()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "Pacific/Kiritimati");

        var me = await player.GetOkAsync<MeDto>("/api/me");

        Assert.Equal(player.Tokens.UserId, me.Id);
        Assert.True(me.IsGuest);
        Assert.Matches(@"^[A-Z][a-z]+ [A-Z][a-z]+ \d{4}$", me.DisplayName);
        Assert.Empty(me.InterestTopicIds);

        // The test clock reads 12:00 UTC on 7 Dec; at UTC+14 it is already 8 Dec.
        Assert.Equal(new DateOnly(2026, 12, 8), me.LocalDate);
    }

    [Fact]
    public async Task Guest_creation_rejects_an_unknown_time_zone()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/guest", new CreateGuestRequest("Mars/Olympus_Mons"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Interests_are_saved_sorted_and_deduplicated()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory);

        var me = await TestPlayer.ReadOkAsync<MeDto>(
            await player.PutAsync("/api/me/interests", new UpdateInterestsRequest([5, 2, 5, 8])));

        Assert.Equal([2, 5, 8], me.InterestTopicIds);
    }

    [Fact]
    public async Task Refresh_rotates_tokens_and_a_replayed_old_token_ends_every_session()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory);
        using var client = factory.CreateClient();
        var original = player.Tokens.RefreshToken;

        var rotated = await RefreshAsync(client, original);
        Assert.NotEqual(original, rotated.RefreshToken);
        Assert.Equal(player.Tokens.UserId, rotated.UserId);

        // A retry right after rotation (e.g. the response was lost) still works.
        var retried = await RefreshAsync(client, original);

        // Replaying the old token later looks like theft: every session of the account ends.
        factory.Clock.Advance(TimeSpan.FromMinutes(3));
        foreach (var token in new[] { original, rotated.RefreshToken, retried.RefreshToken })
        {
            var response = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(token), Ct);
            await TestPlayer.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "invalid_refresh_token");
        }
    }

    [Fact]
    public async Task Access_tokens_expire_after_15_minutes()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory);

        factory.Clock.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal(HttpStatusCode.Unauthorized, (await player.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task The_time_zone_can_change_once_per_24_hours()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "UTC");

        var changed = await TestPlayer.ReadOkAsync<MeDto>(
            await player.PutAsync("/api/me/time-zone", new UpdateTimeZoneRequest("Europe/Belgrade")));
        Assert.Equal("Europe/Belgrade", changed.TimeZone);

        // Re-sending the current zone is a no-op, not a change.
        await TestPlayer.ReadOkAsync<MeDto>(await player.PutAsync("/api/me/time-zone", new UpdateTimeZoneRequest("Europe/Belgrade")));

        await TestPlayer.AssertProblemAsync(
            await player.PutAsync("/api/me/time-zone", new UpdateTimeZoneRequest("America/New_York")),
            HttpStatusCode.Conflict,
            "time_zone_change_too_soon");
        await TestPlayer.AssertProblemAsync(
            await player.PutAsync("/api/me/time-zone", new UpdateTimeZoneRequest("Nowhere/Special")),
            HttpStatusCode.BadRequest);
    }

    private static async Task<AuthTokensDto> RefreshAsync(HttpClient client, string refreshToken) =>
        await TestPlayer.ReadOkAsync<AuthTokensDto>(
            await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken), Ct));
}
