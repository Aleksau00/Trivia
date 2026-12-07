namespace DailyTrivia.Domain.Topics;

/// <summary>The 8 launch topics (PRD §5.1). Ids are stable and used as seed keys.</summary>
public static class TopicCatalog
{
    public static IReadOnlyList<Topic> LaunchTopics { get; } =
    [
        new() { Id = 1, Slug = "science", Name = "Science", AccentColor = "#2F80ED", SortOrder = 1 },
        new() { Id = 2, Slug = "history", Name = "History", AccentColor = "#C2793F", SortOrder = 2 },
        new() { Id = 3, Slug = "geography", Name = "Geography", AccentColor = "#14A3A3", SortOrder = 3 },
        new() { Id = 4, Slug = "arts-literature", Name = "Arts & Literature", AccentColor = "#D9469C", SortOrder = 4 },
        new() { Id = 5, Slug = "entertainment", Name = "Entertainment", AccentColor = "#F2546E", SortOrder = 5 },
        new() { Id = 6, Slug = "sports", Name = "Sports", AccentColor = "#F59E0B", SortOrder = 6 },
        new() { Id = 7, Slug = "nature-animals", Name = "Nature & Animals", AccentColor = "#5DA832", SortOrder = 7 },
        new() { Id = 8, Slug = "technology", Name = "Technology", AccentColor = "#7C5CFA", SortOrder = 8 },
    ];
}
