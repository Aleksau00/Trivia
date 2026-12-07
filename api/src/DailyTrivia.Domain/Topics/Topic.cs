namespace DailyTrivia.Domain.Topics;

/// <summary>A trivia topic a player can pick as an interest (PRD §5.1).</summary>
public sealed class Topic
{
    public int Id { get; init; }

    /// <summary>Stable, URL-safe identifier, e.g. "arts-literature".</summary>
    public required string Slug { get; init; }

    public required string Name { get; set; }

    /// <summary>Accent color (hex) used in chips, charts and the share card (PRD §12.4).</summary>
    public required string AccentColor { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}
