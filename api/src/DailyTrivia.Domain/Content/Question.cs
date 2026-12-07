namespace DailyTrivia.Domain.Content;

/// <summary>A trivia question with its answer options (PRD §11.1).</summary>
public sealed class Question
{
    public const int MaxPromptLength = 300;
    public const int MaxExplanationLength = 280;

    public int Id { get; set; }

    public int TopicId { get; set; }

    public QuestionType Type { get; set; }

    public Difficulty Difficulty { get; set; }

    public required string Prompt { get; set; }

    /// <summary>1–2 sentences shown after answering; required before approval.</summary>
    public required string Explanation { get; set; }

    public string? SourceUrl { get; set; }

    public ContentOrigin Origin { get; set; }

    /// <summary>License and attribution text, e.g. "CC BY-SA 4.0, Open Trivia DB".</summary>
    public string? Attribution { get; set; }

    /// <summary>Identifier in the source dataset, used to avoid duplicate imports.</summary>
    public string? ExternalId { get; set; }

    public QuestionStatus Status { get; set; } = QuestionStatus.Draft;

    public string Language { get; set; } = "en";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<QuestionOption> Options { get; set; } = [];
}

public sealed class QuestionOption
{
    public const int MaxTextLength = 200;

    public int Id { get; set; }

    public int QuestionId { get; set; }

    public required string Text { get; set; }

    /// <summary>Server-side only: never sent to a client before the player answers (PRD §13.3).</summary>
    public bool IsCorrect { get; set; }

    public int SortOrder { get; set; }
}
