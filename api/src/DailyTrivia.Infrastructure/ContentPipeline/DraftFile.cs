using System.Globalization;
using System.Text;
using System.Text.Json;
using DailyTrivia.Domain.Content;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>
/// The two files used to draft explanations in Claude Code instead of through the paid API (ADR 0004):
/// a readable list of questions with instructions, and a JSON array of answers.
/// </summary>
public static class DraftFile
{
    public static string Questions(IReadOnlyList<Question> questions, string answersFileName)
    {
        ArgumentNullException.ThrowIfNull(questions);
        var text = new StringBuilder();
        text.AppendLine("# Questions to draft");
        text.AppendLine();
        text.AppendLine(EnrichmentPrompt.System);
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"Write one JSON array to {answersFileName}, with one object per question:");
        text.AppendLine("""{"id": 12, "explanation": "...", "answerCheck": "agrees", "estimatedDifficulty": "easy"}""");
        text.AppendLine("Add \"answerCheckReason\" when you don't agree, and \"betterTopic\", \"issues\" or \"weakDistractors\"");
        text.AppendLine("only when there is something to report (betterTopic is required for a question with no topic).");
        foreach (var question in questions)
        {
            text.AppendLine();
            text.AppendLine(CultureInfo.InvariantCulture, $"## id {question.Id}");
            text.Append(EnrichmentPrompt.UserMessage(question));
        }

        return text.ToString();
    }

    /// <summary>Reads the answers, keyed by question id. A repeated id keeps the last answer.</summary>
    /// <exception cref="FormatException">The file is not a JSON array of objects that each have a numeric id.</exception>
    public static IReadOnlyDictionary<int, string> ReadAnswers(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("The answers file must be a JSON array.");
            }

            var answers = new Dictionary<int, string>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("id", out var id)
                    || id.ValueKind != JsonValueKind.Number
                    || !id.TryGetInt32(out var questionId))
                {
                    throw new FormatException("Every answer needs a numeric \"id\".");
                }

                answers[questionId] = item.GetRawText();
            }

            return answers;
        }
        catch (JsonException ex)
        {
            throw new FormatException($"The answers file is not valid JSON: {ex.Message}", ex);
        }
    }
}
