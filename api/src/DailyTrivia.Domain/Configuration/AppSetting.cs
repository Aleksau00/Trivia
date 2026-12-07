namespace DailyTrivia.Domain.Configuration;

/// <summary>A server-side tunable (PRD Appendix B). Values are JSON so they can hold numbers, lists or objects.</summary>
public sealed class AppSetting
{
    public required string Key { get; init; }

    public required string ValueJson { get; set; }

    public required string Description { get; set; }
}
