namespace DailyTrivia.Domain.Content;

/// <summary>Whether Claude agrees that the marked answer is correct (PRD §11.4 step 2).</summary>
public enum AnswerVerdict
{
    Agrees,
    Disagrees,
    Unsure,
}

/// <summary>Quality problems Claude can flag for the reviewer (PRD §11.4 step 2).</summary>
public enum QualityIssue
{
    Ambiguous,
    TimeSensitive,
    CulturallyNarrow,
    UnsuitableFor13Plus,
}

/// <summary>
/// Claude's notes on a question from the enrichment step. Advice for the reviewer only: nothing here changes
/// the question by itself except the drafted explanation, and a human approves every question (PRD §11.4 step 5).
/// </summary>
public sealed class AiReview
{
    public required string Model { get; set; }

    public DateTimeOffset ReviewedAt { get; set; }

    /// <summary>True when the question's explanation was written by Claude in this step.</summary>
    public bool ExplanationDrafted { get; set; }

    public AnswerVerdict Verdict { get; set; }

    public required string VerdictReason { get; set; }

    public Difficulty EstimatedDifficulty { get; set; }

    /// <summary>A better-fitting topic, or null when the current topic fits.</summary>
    public int? SuggestedTopicId { get; set; }

    /// <summary>True when the question had no topic and Claude's choice was applied (ADR 0003): the reviewer checks it.</summary>
    public bool TopicAssigned { get; set; }

    public List<QualityIssue> Issues { get; set; } = [];

    public List<DistractorNote> WeakDistractors { get; set; } = [];
}

/// <summary>A wrong option that is too easy to rule out (or arguably right), with a suggested replacement.</summary>
public sealed class DistractorNote
{
    public required string Option { get; set; }

    public required string Replacement { get; set; }

    public required string Reason { get; set; }
}
