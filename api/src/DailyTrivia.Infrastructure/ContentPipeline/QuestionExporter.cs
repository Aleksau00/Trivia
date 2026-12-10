using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Infrastructure.ContentPipeline;

public sealed record AppTopic(int Id, string Slug, string Name, string AccentColor);

/// <param name="Correct">Index of the right answer in <paramref name="Options"/>. The app shuffles before showing them.</param>
public sealed record AppQuestion(
    int Id,
    int TopicId,
    Difficulty Difficulty,
    QuestionType Type,
    string Prompt,
    IReadOnlyList<string> Options,
    int Correct,
    string Explanation);

public sealed record AppQuestionBank(IReadOnlyList<AppTopic> Topics, IReadOnlyList<AppQuestion> Questions);

/// <summary>Writes the question file that ships inside the phone app (PRD §11.4 step 4, ADR 0004).</summary>
public sealed class QuestionExporter(AppDbContext db)
{
    /// <summary>The shape of the file. The app refuses a version it doesn't know.</summary>
    public const int FormatVersion = 1;

    private const string Attribution =
        "Many questions come from Open Trivia DB (opentdb.com) and are shared under the CC BY-SA 4.0 license.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // Keeps apostrophes and accented letters readable; the file is only ever parsed as JSON.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public async Task<AppQuestionBank> BuildAsync(CancellationToken ct)
    {
        var candidates = await db.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => q.TopicId != null && q.Status != QuestionStatus.Archived && q.Status != QuestionStatus.Hidden)
            .OrderBy(q => q.Id)
            .ToListAsync(ct);

        var questions = candidates.Where(QuestionRules.ShipsInApp).Select(q =>
        {
            var options = q.Options.OrderBy(o => o.SortOrder).ToList();
            return new AppQuestion(
                q.Id,
                q.TopicId!.Value,
                q.Difficulty,
                q.Type,
                q.Prompt,
                [.. options.Select(o => o.Text)],
                options.FindIndex(o => o.IsCorrect),
                q.Explanation);
        }).ToList();

        var topics = TopicCatalog.LaunchTopics
            .OrderBy(t => t.SortOrder)
            .Select(t => new AppTopic(t.Id, t.Slug, t.Name, t.AccentColor))
            .ToList();
        return new AppQuestionBank(topics, questions);
    }

    /// <summary>One question per line, so a new export shows up in git as the questions that changed.</summary>
    public static string Serialize(AppQuestionBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);
        var text = new StringBuilder();
        text.Append("{\n\"version\": ").Append(JsonSerializer.Serialize(FormatVersion, Json));
        text.Append(",\n\"attribution\": ").Append(JsonSerializer.Serialize(Attribution, Json));
        text.Append(",\n\"topics\": ").Append(JsonSerializer.Serialize(bank.Topics, Json));
        text.Append(",\n\"questions\": [\n");
        text.AppendJoin(",\n", bank.Questions.Select(q => JsonSerializer.Serialize(q, Json)));
        text.Append("\n]\n}\n");
        return text.ToString();
    }
}
