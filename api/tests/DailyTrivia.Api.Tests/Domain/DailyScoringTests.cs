using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;

namespace DailyTrivia.Api.Tests.Domain;

/// <summary>PRD FR-D9 scoring and its acceptance examples.</summary>
public class DailyScoringTests
{
    private static readonly GameSettings Settings = GameSettings.Defaults;

    [Theory]
    [InlineData(Difficulty.Easy, 0, 75)]
    [InlineData(Difficulty.Medium, 0, 150)]
    [InlineData(Difficulty.Hard, 0, 225)]
    [InlineData(Difficulty.Medium, 10_000, 125)]
    [InlineData(Difficulty.Hard, 20_000, 150)]
    [InlineData(Difficulty.Hard, 21_000, 150)]
    [InlineData(Difficulty.Easy, 5_000, 69)]
    public void Correct_answers_earn_base_points_plus_a_speed_bonus(Difficulty difficulty, int elapsedMs, int expected) =>
        Assert.Equal(expected, DailyScoring.Points(difficulty, isCorrect: true, TimeSpan.FromMilliseconds(elapsedMs), Settings));

    [Fact]
    public void Wrong_answers_score_zero() =>
        Assert.Equal(0, DailyScoring.Points(Difficulty.Hard, isCorrect: false, TimeSpan.Zero, Settings));

    [Fact]
    public void A_perfect_instant_run_scores_675() => Assert.Equal(675, DailyScoring.MaxScore(Settings));

    [Fact]
    public void A_perfect_run_at_the_buzzer_scores_450()
    {
        var total = DailyComposer.SlotDifficulties.Sum(d => DailyScoring.Points(d, isCorrect: true, Settings.TimeLimit, Settings));

        Assert.Equal(450, total);
    }

    [Fact]
    public void Recording_answers_totals_the_attempt_and_completes_it()
    {
        var start = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var attempt = NewAttempt(start);

        // Q1 instant and correct, Q2 timed out by the client, Q3 answered after the deadline, Q4 wrong, Q5 at 10 s.
        Answer(attempt, 0, optionId: 1, isCorrect: true, after: TimeSpan.Zero);
        Answer(attempt, 1, optionId: null, isCorrect: false, after: TimeSpan.FromSeconds(20));
        Answer(attempt, 2, optionId: 1, isCorrect: true, after: TimeSpan.FromSeconds(22));
        Answer(attempt, 3, optionId: 2, isCorrect: false, after: TimeSpan.FromSeconds(3));
        Answer(attempt, 4, optionId: 1, isCorrect: true, after: TimeSpan.FromSeconds(10));

        Assert.Equal([75, 0, 0, 0, 188], attempt.Slots.Select(s => s.Points));
        Assert.Equal(263, attempt.Score);
        Assert.Equal(2, attempt.CorrectCount);
        Assert.True(attempt.Slots[2].TimedOut);
        Assert.Equal(21_500, attempt.Slots[2].ElapsedMs);
        Assert.Equal(0 + 20_000 + 21_500 + 3_000 + 10_000, attempt.TotalElapsedMs);
        Assert.Equal(DailyAttemptStatus.Completed, attempt.Status);
        Assert.Null(attempt.CurrentSlot);
    }

    [Fact]
    public void An_undelivered_question_cannot_be_answered()
    {
        var attempt = NewAttempt(DateTimeOffset.UnixEpoch);

        Assert.Throws<InvalidOperationException>(() =>
            attempt.RecordAnswer(attempt.Slots[0], 1, isCorrect: true, DateTimeOffset.UnixEpoch, Settings));
    }

    private static void Answer(DailyAttempt attempt, int slotIndex, int? optionId, bool isCorrect, TimeSpan after)
    {
        var slot = attempt.Slots[slotIndex];
        Assert.Same(slot, attempt.CurrentSlot);
        slot.DeliveredAt = attempt.StartedAt.AddMinutes(slotIndex);
        attempt.RecordAnswer(slot, optionId, isCorrect, slot.DeliveredAt.Value + after, Settings);
    }

    private static DailyAttempt NewAttempt(DateTimeOffset start) => new()
    {
        Id = Guid.NewGuid(),
        StartedAt = start,
        Slots =
        [
            .. DailyComposer.SlotDifficulties.Select((difficulty, i) => new DailyAttemptSlot
            {
                SlotIndex = i,
                QuestionId = i + 1,
                TopicId = 1,
                Difficulty = difficulty,
                OptionOrder = [1, 2, 3, 4],
            }),
        ],
    };
}
