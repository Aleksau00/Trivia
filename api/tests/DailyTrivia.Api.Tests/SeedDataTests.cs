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
}
