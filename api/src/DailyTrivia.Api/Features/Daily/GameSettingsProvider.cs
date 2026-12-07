using System.Globalization;
using System.Text.Json;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DailyTrivia.Api.Features.Daily;

/// <summary>Reads the Daily Challenge tunables from app_config (PRD Appendix B), cached briefly.</summary>
public sealed class GameSettingsProvider(AppDbContext db, IMemoryCache cache)
{
    private const string CacheKey = "game-settings";

    private static readonly string[] Keys =
        ["daily.timer_seconds", "daily.grace_seconds", "scoring.base_points", "scoring.speed_bonus_max"];

    public async Task<GameSettings> GetAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(CacheKey, out GameSettings? cached) && cached is not null)
        {
            return cached;
        }

        var values = await db.AppSettings
            .AsNoTracking()
            .Where(s => Keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.ValueJson, ct);

        var settings = Parse(values);
        cache.Set(CacheKey, settings, TimeSpan.FromMinutes(1));
        return settings;
    }

    /// <summary>Builds settings from raw JSON values; a missing key keeps its default.</summary>
    public static GameSettings Parse(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var defaults = GameSettings.Defaults;
        var settings = defaults with
        {
            TimerSeconds = Number(values, "daily.timer_seconds") ?? defaults.TimerSeconds,
            GraceSeconds = Number(values, "daily.grace_seconds") ?? defaults.GraceSeconds,
            SpeedBonusMax = Number(values, "scoring.speed_bonus_max") ?? defaults.SpeedBonusMax,
        };

        if (values.TryGetValue("scoring.base_points", out var json))
        {
            var points = JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? [];
            settings = settings with
            {
                EasyPoints = points.GetValueOrDefault("easy", defaults.EasyPoints),
                MediumPoints = points.GetValueOrDefault("medium", defaults.MediumPoints),
                HardPoints = points.GetValueOrDefault("hard", defaults.HardPoints),
            };
        }

        return settings;
    }

    private static double? Number(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var json) ? double.Parse(json, CultureInfo.InvariantCulture) : null;
}
