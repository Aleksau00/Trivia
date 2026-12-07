namespace DailyTrivia.Domain.Content;

/// <summary>
/// A topic's shared easy/medium/hard questions for one calendar date (PRD §5.2).
/// Every player with the topic who gets a slot of that difficulty on that date gets the same question.
/// </summary>
public sealed class DailyTrio
{
    public DateOnly Date { get; set; }

    public int TopicId { get; set; }

    public int EasyQuestionId { get; set; }

    public int MediumQuestionId { get; set; }

    public int HardQuestionId { get; set; }

    public int QuestionIdFor(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => EasyQuestionId,
        Difficulty.Medium => MediumQuestionId,
        Difficulty.Hard => HardQuestionId,
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, null),
    };

    /// <summary>
    /// A daily question may be used in practice only after its date has ended everywhere on Earth,
    /// i.e. from date + 1 at 12:00 UTC (PRD FR-P4).
    /// </summary>
    public static DateTimeOffset PracticeEligibleFrom(DateOnly date) =>
        new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddHours(36);
}
