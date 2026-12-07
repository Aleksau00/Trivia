using System.Net;
using DailyTrivia.Api.Features.Daily;
using DailyTrivia.Api.Features.Profile;
using DailyTrivia.Api.Tests.Infrastructure;
using DailyTrivia.Domain.Content;

namespace DailyTrivia.Api.Tests;

/// <summary>The Daily Challenge end to end over HTTP (PRD §5.2).</summary>
public class DailyFlowTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly Difficulty[] SlotDifficulties =
        [Difficulty.Easy, Difficulty.Easy, Difficulty.Medium, Difficulty.Medium, Difficulty.Hard];

    [Fact]
    public async Task A_guest_plays_a_perfect_instant_daily_and_scores_675()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "UTC", 1, 2);

        var today = await player.GetOkAsync<DailyTodayDto>("/api/daily/today");
        Assert.Equal(DailyStatus.NotStarted, today.Status);
        Assert.True(today.HasInterests);

        var started = await player.StartAsync();
        Assert.Equal(DailyStatus.InProgress, started.Status);

        var topics = new List<int>();
        for (var slot = 0; slot < 5; slot++)
        {
            var response = await player.GetAsync("/api/daily/today/question");
            var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            // FR-D4: nothing about the correct answer reaches the client before it answers.
            Assert.DoesNotContain("correct", raw, StringComparison.OrdinalIgnoreCase);

            var question = await TestPlayer.ReadOkAsync<DailyQuestionDto>(response);
            Assert.Equal(slot, question.SlotIndex);
            Assert.Equal(SlotDifficulties[slot], question.Difficulty);
            Assert.Equal(question.Type == QuestionType.TrueFalse ? 2 : 4, question.Options.Count);
            Assert.Equal(20_000, question.RemainingMs);
            topics.Add(question.TopicId);

            var answer = await player.AnswerAsync(slot, await player.CorrectOptionIndexAsync(slot));
            Assert.True(answer.IsCorrect);
            Assert.False(string.IsNullOrWhiteSpace(answer.Explanation));
            Assert.Equal(slot == 4, answer.AttemptFinished);
        }

        // FR-D1 acceptance: with {Science, History}, one topic gets 3 slots and the other 2.
        Assert.Equal([2, 3], topics.GroupBy(t => t).Select(g => g.Count()).Order());

        var result = await player.GetOkAsync<DailyResultDto>($"/api/daily/{today.LocalDate:yyyy-MM-dd}/result");
        Assert.Equal(DailyStatus.Completed, result.Status);
        Assert.Equal(675, result.Score);
        Assert.Equal(675, result.MaxScore);
        Assert.Equal(5, result.CorrectCount);
        Assert.Equal(0, result.TotalElapsedMs);
        Assert.All(result.Slots, s => Assert.Equal(s.CorrectAnswer, s.ChosenAnswer));

        // FR-D3: one attempt per day, no retries.
        Assert.Equal(DailyStatus.Completed, (await player.StartAsync()).Status);
        await TestPlayer.AssertProblemAsync(
            await player.GetAsync("/api/daily/today/question"), HttpStatusCode.Conflict, "daily_finished");
    }

    [Fact]
    public async Task Playing_requires_interests_and_a_started_daily()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory);

        Assert.False((await player.GetOkAsync<DailyTodayDto>("/api/daily/today")).HasInterests);
        await TestPlayer.AssertProblemAsync(
            await player.PostAsync("/api/daily/today/start", new { }), HttpStatusCode.Conflict, "interests_required");
        await TestPlayer.AssertProblemAsync(
            await player.PutAsync("/api/me/interests", new UpdateInterestsRequest([99])), HttpStatusCode.BadRequest);
        await TestPlayer.AssertProblemAsync(
            await player.PutAsync("/api/me/interests", new UpdateInterestsRequest([])), HttpStatusCode.BadRequest);

        await TestPlayer.AssertProblemAsync(
            await player.GetAsync("/api/daily/today/question"), HttpStatusCode.Conflict, "daily_not_started");
        await TestPlayer.AssertProblemAsync(
            await player.PostAsync("/api/daily/today/answer", new SubmitAnswerRequest(0, 0)), HttpStatusCode.Conflict, "daily_not_started");
    }

    [Fact]
    public async Task A_question_left_open_times_out_and_the_player_moves_on()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "UTC", 3);
        await player.StartAsync();

        var first = await player.QuestionAsync();
        Assert.Equal(0, first.SlotIndex);

        // Fetching again mid-question keeps the running clock (FR-D7).
        factory.Clock.Advance(TimeSpan.FromSeconds(5));
        var again = await player.QuestionAsync();
        Assert.Equal(0, again.SlotIndex);
        Assert.Equal(15_000, again.RemainingMs);

        // The app closes; when the player returns, the expired question scored 0 and the next one is served.
        factory.Clock.Advance(TimeSpan.FromSeconds(30));
        var next = await player.QuestionAsync();
        Assert.Equal(1, next.SlotIndex);

        var expired = await player.AnswerAsync(0, 0);
        Assert.True(expired.TimedOut);
        Assert.Equal(0, expired.Points);
        Assert.Null(expired.ChosenOptionIndex);

        // A client-side timeout (no option) also scores 0.
        var timeout = await player.AnswerAsync(1, null);
        Assert.True(timeout.TimedOut);
        Assert.False(timeout.IsCorrect);
        Assert.Equal(0, timeout.Points);
    }

    [Fact]
    public async Task An_answer_after_the_deadline_is_a_timeout()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "UTC", 5);
        await player.StartAsync();
        await player.QuestionAsync();
        var correct = await player.CorrectOptionIndexAsync(0);

        factory.Clock.Advance(TimeSpan.FromSeconds(21.6));
        var answer = await player.AnswerAsync(0, correct);

        Assert.True(answer.TimedOut);
        Assert.False(answer.IsCorrect);
        Assert.Equal(0, answer.Points);
    }

    [Fact]
    public async Task Answering_twice_returns_the_first_result()
    {
        factory.SkipIfUnavailable();
        using var player = await TestPlayer.CreateAsync(factory, "UTC", 6, 7, 8);
        await player.StartAsync();
        await player.QuestionAsync();
        var correct = await player.CorrectOptionIndexAsync(0);

        factory.Clock.Advance(TimeSpan.FromSeconds(10));
        var first = await player.AnswerAsync(0, correct);
        var retry = await player.AnswerAsync(0, (correct + 1) % 2);

        Assert.Equal(first, retry);
        Assert.Equal(63, first.Points); // easy, 10 s of 20 left: 50 × 1.25 = 62.5 → 63
        await TestPlayer.AssertProblemAsync(
            await player.PostAsync("/api/daily/today/answer", new SubmitAnswerRequest(2, 0)),
            HttpStatusCode.Conflict,
            "question_not_delivered");
    }

    [Fact]
    public async Task Players_with_the_same_topic_share_its_trio_but_not_the_extras()
    {
        factory.SkipIfUnavailable();
        using var alice = await TestPlayer.CreateAsync(factory, "UTC", 4);
        using var bob = await TestPlayer.CreateAsync(factory, "UTC", 4);

        var alicePrompts = await PlayThroughAsync(alice);
        var bobPrompts = await PlayThroughAsync(bob);

        // S1, S3 and S5 come from the shared Arts & Literature trio (FR-D1, k = 1).
        Assert.Equal([alicePrompts[0], alicePrompts[2], alicePrompts[4]], [bobPrompts[0], bobPrompts[2], bobPrompts[4]]);

        // S2 and S4 are extras: never the trio's question of the same difficulty.
        Assert.NotEqual(alicePrompts[0], alicePrompts[1]);
        Assert.NotEqual(alicePrompts[2], alicePrompts[3]);
        Assert.Equal(5, alicePrompts.Distinct().Count());
    }

    private static async Task<List<string>> PlayThroughAsync(TestPlayer player)
    {
        await player.StartAsync();
        var prompts = new List<string>();
        for (var slot = 0; slot < 5; slot++)
        {
            prompts.Add((await player.QuestionAsync()).Prompt);
            await player.AnswerAsync(slot, null);
        }

        return prompts;
    }
}
