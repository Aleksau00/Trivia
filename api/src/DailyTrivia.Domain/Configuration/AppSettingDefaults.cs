namespace DailyTrivia.Domain.Configuration;

/// <summary>Default values for the server-side tunables in PRD Appendix B.</summary>
public static class AppSettingDefaults
{
    public static IReadOnlyList<AppSetting> All { get; } =
    [
        Setting("daily.slots", """["easy","easy","medium","medium","hard"]""", "Difficulty of each Daily Challenge slot, in order."),
        Setting("daily.timer_seconds", "20", "Seconds per Daily Challenge question."),
        Setting("daily.grace_seconds", "1.5", "Network grace added to the server-side timer."),
        Setting("daily.extended_time_factor", "1.5", "Timer multiplier for the extended-time accessibility option."),
        Setting("scoring.base_points", """{"easy":50,"medium":100,"hard":150}""", "Base points per difficulty."),
        Setting("scoring.speed_bonus_max", "0.5", "Maximum speed bonus as a fraction of base points."),
        Setting("practice.free_rounds", "3", "Free practice rounds per local day."),
        Setting("practice.max_ad_rounds", "2", "Extra practice rounds unlockable with rewarded ads per day."),
        Setting("practice.max_review_items", "2", "Maximum mistake-review items per practice round."),
        Setting("review.intervals_days", "[1,3,7,14]", "Mistake-review intervals in days."),
        Setting("streak.freeze_cap", "2", "Maximum streak freezes held."),
        Setting("streak.freeze_every_days", "7", "A freeze is earned every N consecutive streak days."),
        Setting("streak.restore_window_hours", "48", "Hours after a missed day during which an ad can restore the streak."),
        Setting("streak.restores_per_7_days", "1", "Ad streak restores allowed per rolling 7 days."),
        Setting("ads.bonus_freeze_enabled", "false", "Whether the rewarded 'bonus freeze' placement is enabled."),
        Setting("xp.practice_per_correct", "5", "Practice XP per correct answer."),
        Setting("xp.level_step", "100", "XP to go from level L to L+1 is level_step x L."),
        Setting("reports.auto_hide_threshold", "3", "Open reports that hide a question from practice."),
        Setting("notifications.reminder_default", "\"19:00\"", "Default daily reminder time (local)."),
        Setting("notifications.at_risk_time", "\"21:00\"", "Streak-at-risk nudge time (local)."),
        Setting("content.buffer_alert_days", "14", "Alert when fewer scheduled daily days remain for a topic."),
        Setting("content.schedule_ahead_days", "30", "How far ahead the auto-planner schedules daily trios."),
    ];

    private static AppSetting Setting(string key, string valueJson, string description) =>
        new() { Key = key, ValueJson = valueJson, Description = description };
}
