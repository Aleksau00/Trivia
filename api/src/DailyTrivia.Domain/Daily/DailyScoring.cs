using DailyTrivia.Domain.Content;

namespace DailyTrivia.Domain.Daily;

/// <summary>Daily Challenge scoring (PRD FR-D9).</summary>
public static class DailyScoring
{
    /// <summary>
    /// points = base × (1 + bonusMax × max(0, (limit − elapsed) / limit)), rounded; 0 when wrong or timed out.
    /// An answer inside the network grace window scores base points with no speed bonus.
    /// </summary>
    public static int Points(Difficulty difficulty, bool isCorrect, TimeSpan elapsed, GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!isCorrect)
        {
            return 0;
        }

        var limitMs = settings.TimeLimit.TotalMilliseconds;
        var remainingShare = Math.Clamp((limitMs - elapsed.TotalMilliseconds) / limitMs, 0, 1);
        var points = settings.BasePoints(difficulty) * (1 + (settings.SpeedBonusMax * remainingShare));
        return (int)Math.Round(points, MidpointRounding.AwayFromZero);
    }

    /// <summary>The best possible daily score: every slot correct and instant (675 with the defaults).</summary>
    public static int MaxScore(GameSettings settings) =>
        DailyComposer.SlotDifficulties.Sum(difficulty => Points(difficulty, isCorrect: true, TimeSpan.Zero, settings));
}
