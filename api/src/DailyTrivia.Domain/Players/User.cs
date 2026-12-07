namespace DailyTrivia.Domain.Players;

/// <summary>A player account. Every account starts as a guest (PRD FR-A1).</summary>
public sealed class User
{
    public const int MaxDisplayNameLength = 40;

    public Guid Id { get; init; }

    public required string DisplayName { get; set; }

    public bool IsGuest { get; set; } = true;

    /// <summary>IANA time zone of the player's device; defines their local date (PRD FR-Z1).</summary>
    public required string TimeZoneId { get; set; }

    public DateTimeOffset? TimeZoneChangedAt { get; set; }

    /// <summary>Topics the player picked; empty until onboarding is finished (PRD FR-T1).</summary>
    public List<int> InterestTopicIds { get; set; } = [];

    public DateTimeOffset CreatedAt { get; init; }
}
