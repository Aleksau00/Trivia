using DailyTrivia.Domain.Content;

namespace DailyTrivia.Domain.Daily;

/// <summary>Daily Challenge tunables, loaded from app_config (PRD Appendix B).</summary>
public sealed record GameSettings(
    double TimerSeconds,
    double GraceSeconds,
    int EasyPoints,
    int MediumPoints,
    int HardPoints,
    double SpeedBonusMax)
{
    public static GameSettings Defaults { get; } = new(20, 1.5, 50, 100, 150, 0.5);

    public TimeSpan TimeLimit => TimeSpan.FromSeconds(TimerSeconds);

    /// <summary>Time limit plus network grace: answers after this count as timeouts (PRD FR-D5).</summary>
    public TimeSpan Deadline => TimeSpan.FromSeconds(TimerSeconds + GraceSeconds);

    public int BasePoints(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => EasyPoints,
        Difficulty.Medium => MediumPoints,
        Difficulty.Hard => HardPoints,
        _ => throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, null),
    };
}
