using DailyTrivia.Domain.Configuration;
using DailyTrivia.Domain.Topics;

namespace DailyTrivia.Api.Tests;

public class SeedDataTests
{
    [Fact]
    public void Launch_topics_match_the_prd()
    {
        string[] expected =
        [
            "science", "history", "geography", "arts-literature",
            "entertainment", "sports", "nature-animals", "technology",
        ];

        Assert.Equal(expected, TopicCatalog.LaunchTopics.OrderBy(t => t.SortOrder).Select(t => t.Slug));
        Assert.Equal(8, TopicCatalog.LaunchTopics.Select(t => t.Id).Distinct().Count());
        Assert.All(TopicCatalog.LaunchTopics, t => Assert.Matches("^#[0-9A-F]{6}$", t.AccentColor));
    }

    [Fact]
    public void Setting_defaults_are_unique_and_valid_json()
    {
        var keys = AppSettingDefaults.All.Select(s => s.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(AppSettingDefaults.All, s => System.Text.Json.JsonDocument.Parse(s.ValueJson).Dispose());
        Assert.Equal("20", AppSettingDefaults.All.Single(s => s.Key == "daily.timer_seconds").ValueJson);
    }
}
