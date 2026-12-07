using System.Text.Json;
using System.Text.Json.Serialization;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Infrastructure.Seed;

/// <summary>
/// Loads a small set of approved questions so the daily can be played locally before the
/// Open Trivia DB importer exists. Development only; does nothing once any question exists.
/// </summary>
public static class DevQuestionSeeder
{
    private const string ResourceName = "DailyTrivia.Infrastructure.Seed.dev-questions.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<int> SeedAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (await db.Questions.AnyAsync(ct))
        {
            return 0;
        }

        var questions = Load().Select(seed => ToQuestion(seed, now)).ToList();
        db.Questions.AddRange(questions);
        await db.SaveChangesAsync(ct);
        return questions.Count;
    }

    internal static IReadOnlyList<SeedQuestion> Load()
    {
        using var stream = typeof(DevQuestionSeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");
        return JsonSerializer.Deserialize<List<SeedQuestion>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("The dev question seed is empty.");
    }

    private static Question ToQuestion(SeedQuestion seed, DateTimeOffset now)
    {
        var topic = TopicCatalog.LaunchTopics.SingleOrDefault(t => t.Slug == seed.Topic)
            ?? throw new InvalidOperationException($"Unknown topic slug '{seed.Topic}' in the dev seed.");

        return new Question
        {
            TopicId = topic.Id,
            Type = seed.Type,
            Difficulty = seed.Difficulty,
            Prompt = seed.Prompt,
            Explanation = seed.Explanation,
            Origin = ContentOrigin.Manual,
            Status = QuestionStatus.Approved,
            CreatedAt = now,
            UpdatedAt = now,
            Options =
            [
                .. seed.Options.Select((text, i) => new QuestionOption
                {
                    Text = text,
                    IsCorrect = i == seed.Answer,
                    SortOrder = i,
                }),
            ],
        };
    }

    internal sealed record SeedQuestion(
        string Topic,
        Difficulty Difficulty,
        string Prompt,
        IReadOnlyList<string> Options,
        int Answer,
        string Explanation,
        QuestionType Type = QuestionType.MultipleChoice);
}
