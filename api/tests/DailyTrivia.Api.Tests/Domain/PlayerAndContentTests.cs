using System.Text.RegularExpressions;
using DailyTrivia.Api.Features.Daily;
using DailyTrivia.Domain.Configuration;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Domain.Players;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure.Seed;

namespace DailyTrivia.Api.Tests.Domain;

public partial class PlayerAndContentTests
{
    [Fact]
    public void Local_date_follows_the_players_time_zone()
    {
        // 2026-12-07 11:30 UTC is already the 8th in Kiribati (UTC+14) and still the 7th in American Samoa (UTC−11).
        var now = new DateTimeOffset(2026, 12, 7, 11, 30, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 8), PlayerClock.LocalDate(now, "Pacific/Kiritimati"));
        Assert.Equal(new DateOnly(2026, 12, 7), PlayerClock.LocalDate(now, "Pacific/Pago_Pago"));
        Assert.Equal(new DateOnly(2026, 12, 7), PlayerClock.LocalDate(now, "Europe/Belgrade"));
    }

    [Theory]
    [InlineData("Europe/Belgrade", true)]
    [InlineData("UTC", true)]
    [InlineData("Mars/Olympus_Mons", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Time_zones_are_validated(string? zone, bool valid) => Assert.Equal(valid, PlayerClock.IsValidTimeZone(zone));

    [Fact]
    public void Generated_display_names_are_friendly_and_fit_the_column()
    {
        var random = new Random(42);
        for (var i = 0; i < 200; i++)
        {
            var name = DisplayNameGenerator.Generate(random);
            Assert.Matches(DisplayNamePattern(), name);
            Assert.True(name.Length <= User.MaxDisplayNameLength);
        }
    }

    [Fact]
    public void Game_settings_from_app_config_defaults_match_the_prd()
    {
        var values = AppSettingDefaults.All.ToDictionary(s => s.Key, s => s.ValueJson);

        Assert.Equal(GameSettings.Defaults, GameSettingsProvider.Parse(values));
    }

    [Fact]
    public void Game_settings_read_overridden_values()
    {
        var settings = GameSettingsProvider.Parse(new Dictionary<string, string>
        {
            ["daily.timer_seconds"] = "30",
            ["scoring.base_points"] = """{"easy":10,"medium":20,"hard":30}""",
        });

        Assert.Equal(30, settings.TimerSeconds);
        Assert.Equal(1.5, settings.GraceSeconds);
        Assert.Equal((10, 20, 30), (settings.EasyPoints, settings.MediumPoints, settings.HardPoints));
    }

    [Fact]
    public void Dev_seed_covers_every_topic_and_difficulty_with_valid_questions()
    {
        var seed = DevQuestionSeeder.Load();

        foreach (var topic in TopicCatalog.LaunchTopics)
        {
            foreach (var difficulty in Enum.GetValues<Difficulty>())
            {
                Assert.True(
                    seed.Count(q => q.Topic == topic.Slug && q.Difficulty == difficulty) >= 2,
                    $"{topic.Slug}/{difficulty} needs at least two questions.");
            }
        }

        Assert.All(seed, q =>
        {
            Assert.Equal(q.Type == QuestionType.TrueFalse ? 2 : 4, q.Options.Count);
            Assert.InRange(q.Answer, 0, q.Options.Count - 1);
            Assert.InRange(q.Prompt.Length, 1, Question.MaxPromptLength);
            Assert.InRange(q.Explanation.Length, 1, Question.MaxExplanationLength);
            Assert.Equal(q.Options.Count, q.Options.Distinct().Count());
        });
        Assert.Equal(seed.Count, seed.Select(q => q.Prompt).Distinct().Count());
    }

    [GeneratedRegex(@"^[A-Z][a-z]+ [A-Z][a-z]+ \d{4}$")]
    private static partial Regex DisplayNamePattern();
}
