using DailyTrivia.Domain.Content;

namespace DailyTrivia.Domain.Daily;

public enum DailyAttemptStatus
{
    InProgress,
    Completed,

    /// <summary>The local date ended before all 5 questions were answered (PRD FR-D7).</summary>
    Incomplete,
}

/// <summary>A player's single attempt at one local date's Daily Challenge (PRD FR-D3).</summary>
public sealed class DailyAttempt
{
    public Guid Id { get; init; }

    public Guid UserId { get; init; }

    public DateOnly LocalDate { get; init; }

    public DailyAttemptStatus Status { get; set; } = DailyAttemptStatus.InProgress;

    public DateTimeOffset StartedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; set; }

    public int Score { get; set; }

    public int CorrectCount { get; set; }

    public int TotalElapsedMs { get; set; }

    public List<DailyAttemptSlot> Slots { get; set; } = [];

    /// <summary>The first slot that has not been answered yet, or null when all are answered.</summary>
    public DailyAttemptSlot? CurrentSlot => Slots.OrderBy(s => s.SlotIndex).FirstOrDefault(s => s.AnsweredAt is null);

    /// <summary>Records an answer (or a timeout when <paramref name="optionId"/> is null) for the current slot.</summary>
    public void RecordAnswer(DailyAttemptSlot slot, int? optionId, bool isCorrect, DateTimeOffset now, GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(settings);
        if (slot.DeliveredAt is null)
        {
            throw new InvalidOperationException("A question must be delivered before it can be answered.");
        }

        var elapsed = now - slot.DeliveredAt.Value;
        var timedOut = optionId is null || elapsed > settings.Deadline;
        if (elapsed > settings.Deadline)
        {
            elapsed = settings.Deadline;
        }

        slot.AnsweredAt = now;
        slot.ChosenOptionId = timedOut ? null : optionId;
        slot.TimedOut = timedOut;
        slot.IsCorrect = !timedOut && isCorrect;
        slot.ElapsedMs = (int)Math.Round(elapsed.TotalMilliseconds);
        slot.Points = DailyScoring.Points(slot.Difficulty, slot.IsCorrect.Value, elapsed, settings);

        Score = Slots.Sum(s => s.Points);
        CorrectCount = Slots.Count(s => s.IsCorrect == true);
        TotalElapsedMs = Slots.Sum(s => s.ElapsedMs ?? 0);

        if (Slots.All(s => s.AnsweredAt is not null))
        {
            Status = DailyAttemptStatus.Completed;
            CompletedAt = now;
        }
    }
}

public sealed class DailyAttemptSlot
{
    public Guid AttemptId { get; init; }

    public int SlotIndex { get; init; }

    public int QuestionId { get; init; }

    public int TopicId { get; init; }

    public Difficulty Difficulty { get; init; }

    /// <summary>True for the unshared questions that fill S2 and S4 for single-topic players.</summary>
    public bool IsExtra { get; init; }

    /// <summary>Option ids in the order this player sees them (shuffled per player, PRD FR-D4).</summary>
    public List<int> OptionOrder { get; set; } = [];

    public DateTimeOffset? DeliveredAt { get; set; }

    public DateTimeOffset? AnsweredAt { get; set; }

    public int? ChosenOptionId { get; set; }

    public bool? IsCorrect { get; set; }

    public bool TimedOut { get; set; }

    public int? ElapsedMs { get; set; }

    public int Points { get; set; }
}
