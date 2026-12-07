namespace DailyTrivia.Domain.Content;

/// <summary>Question difficulty tier (PRD §5.2, §11.1).</summary>
public enum Difficulty
{
    Easy,
    Medium,
    Hard,
}

/// <summary>Question format (PRD §11.1). Image questions add an image to either type (M2).</summary>
public enum QuestionType
{
    MultipleChoice,
    TrueFalse,
}

/// <summary>Content lifecycle (PRD §11.2). Only <see cref="Approved"/> questions reach players.</summary>
public enum QuestionStatus
{
    Draft,
    InReview,
    Approved,
    Hidden,
    Archived,
}

/// <summary>Where a question came from, for licensing and provenance (PRD §11.5).</summary>
public enum ContentOrigin
{
    Manual,
    OpenTdb,
    Ai,
}
