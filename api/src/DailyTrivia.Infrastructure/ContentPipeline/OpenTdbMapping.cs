using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>Turns Open Trivia DB questions into draft questions for review (PRD §11.4 step 1, §11.5).</summary>
public static partial class OpenTdbMapping
{
    public const string Attribution = "Open Trivia DB (opentdb.com), CC BY-SA 4.0";

    /// <summary>
    /// Source category → topic slug (ADR 0003). Names are matched exactly as the API lists them; an unknown name is
    /// reported, not guessed. General Knowledge is in <see cref="UnassignedCategories"/> instead.
    /// </summary>
    public static IReadOnlyDictionary<string, string> CategoryTopics { get; } = new Dictionary<string, string>
    {
        ["Science & Nature"] = "science",
        ["Science: Mathematics"] = "science",
        ["History"] = "history",
        ["Politics"] = "history",
        ["Geography"] = "geography",
        ["Art"] = "arts-literature",
        ["Entertainment: Books"] = "arts-literature",
        ["Entertainment: Musicals & Theatres"] = "arts-literature",
        ["Mythology"] = "arts-literature",
        ["Entertainment: Film"] = "entertainment",
        ["Entertainment: Music"] = "entertainment",
        ["Entertainment: Television"] = "entertainment",
        ["Entertainment: Video Games"] = "entertainment",
        ["Entertainment: Board Games"] = "entertainment",
        ["Entertainment: Comics"] = "entertainment",
        ["Entertainment: Japanese Anime & Manga"] = "entertainment",
        ["Entertainment: Cartoon & Animations"] = "entertainment",
        ["Celebrities"] = "entertainment",
        ["Sports"] = "sports",
        ["Animals"] = "nature-animals",
        ["Science: Computers"] = "technology",
        ["Science: Gadgets"] = "technology",
        ["Vehicles"] = "technology",
    };

    /// <summary>
    /// Categories whose questions span every topic. They are imported without a topic; Claude's topic check (or the
    /// curator) assigns one before approval.
    /// </summary>
    public static IReadOnlySet<string> UnassignedCategories { get; } = new HashSet<string> { "General Knowledge" };

    /// <summary>True when the category is imported; <paramref name="topicId"/> is null for an unassigned category.</summary>
    public static bool TryMapCategory(string category, out int? topicId)
    {
        topicId = null;
        if (CategoryTopics.TryGetValue(category, out var slug))
        {
            topicId = TopicCatalog.LaunchTopics.Single(t => t.Slug == slug).Id;
            return true;
        }

        return UnassignedCategories.Contains(category);
    }

    /// <summary>
    /// Maps one source question to a draft, or returns why it was skipped. Imported questions have no explanation
    /// yet; a reviewer (or the AI enrichment step) adds one before approval.
    /// </summary>
    public static (Question? Question, string? SkipReason) ToDraft(OpenTdbQuestion source, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!TryMapCategory(source.Category, out var topicId))
        {
            return (null, $"category '{source.Category}' maps to no topic");
        }

        if (!TryParseDifficulty(source.Difficulty, out var difficulty))
        {
            return (null, $"unknown difficulty '{source.Difficulty}'");
        }

        var correct = Normalize(source.CorrectAnswer);
        var incorrect = source.IncorrectAnswers.Select(Normalize).ToList();
        List<QuestionOption> options;
        QuestionType type;
        if (source.Type == "boolean")
        {
            // True/False keeps its natural order; players see it that way too.
            type = QuestionType.TrueFalse;
            options =
            [
                new() { Text = "True", IsCorrect = correct == "True", SortOrder = 0 },
                new() { Text = "False", IsCorrect = correct == "False", SortOrder = 1 },
            ];
        }
        else if (source.Type == "multiple")
        {
            type = QuestionType.MultipleChoice;
            options = [.. new[] { correct }.Concat(incorrect)
                .Select((text, i) => new QuestionOption { Text = text, IsCorrect = i == 0, SortOrder = i })];
        }
        else
        {
            return (null, $"unknown type '{source.Type}'");
        }

        var question = new Question
        {
            TopicId = topicId,
            Type = type,
            Difficulty = difficulty,
            Prompt = Normalize(source.Question),
            Explanation = string.Empty,
            Origin = ContentOrigin.OpenTdb,
            Attribution = Attribution,
            ExternalId = ExternalIdFor(source),
            Status = QuestionStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now,
            Options = options,
        };

        var problems = QuestionRules.Validate(question, forApproval: false);
        return problems.Count == 0
            ? (question, null)
            : (null, string.Join(" ", problems.SelectMany(p => p.Value)));
    }

    /// <summary>
    /// Open Trivia DB has no public question ids, so the id is a hash of the question and its answer.
    /// Re-importing the same question then hits the unique (origin, external_id) index.
    /// </summary>
    public static string ExternalIdFor(OpenTdbQuestion source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var key = $"{Normalize(source.Question).ToUpperInvariant()}|{Normalize(source.CorrectAnswer).ToUpperInvariant()}";
        return "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }

    /// <summary>Trims and collapses whitespace; the API text is already decoded.</summary>
    public static string Normalize(string text) => Whitespace().Replace(text ?? string.Empty, " ").Trim();

    private static bool TryParseDifficulty(string value, out Difficulty difficulty) =>
        Enum.TryParse(value, ignoreCase: true, out difficulty) && Enum.IsDefined(difficulty);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
