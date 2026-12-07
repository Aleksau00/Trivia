namespace DailyTrivia.Domain.Players;

/// <summary>Works out a player's local calendar date (PRD §5.5).</summary>
public static class PlayerClock
{
    /// <summary>A player may change time zone at most once per 24 hours (PRD FR-Z3).</summary>
    public static readonly TimeSpan TimeZoneChangeCooldown = TimeSpan.FromHours(24);

    public static bool IsValidTimeZone(string? timeZoneId) =>
        !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out _);

    public static DateOnly LocalDate(DateTimeOffset utcNow, string timeZoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, zone).DateTime);
    }
}
