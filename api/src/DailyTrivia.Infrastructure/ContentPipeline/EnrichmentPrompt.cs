using System.Globalization;
using System.Text;
using System.Text.Json;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>
/// The enrichment request and its strict JSON answer (PRD §11.4 step 2): an explanation, an answer check,
/// a difficulty estimate, a topic check, quality issues and weak distractors. Kept free of the SDK so it can be tested.
/// </summary>
public static class EnrichmentPrompt
{
    public const string AnswerAgrees = "agrees";
    public const string NoBetterTopic = "none";

    public static readonly string System = $"""
        You review trivia questions for Daily Trivia, a mobile quiz app for players aged 13 and up.
        Each question has exactly one option marked correct. A human curator reads your notes before any
        question reaches players, so be accurate rather than agreeable: your answer check is how they catch mistakes.

        For the question you are given, return:
        - explanation: shown to the player right after they answer. 1-2 sentences, at most {Question.MaxExplanationLength} characters.
          Say why the correct answer is right and add one memorable fact. Don't restate the question or open with
          "The answer is". Plain, friendly English, no emoji. Only state facts you are confident are true; leave out
          anything you would need to look up.
        - answerCheck: "agrees" if the marked answer is correct and no other option is also correct; "disagrees" if
          it is wrong, or another option is also correct; "unsure" if you can't confirm it. If you disagree, write the
          explanation for the answer you believe is correct.
        - answerCheckReason: one short sentence on how you decided.
        - estimatedDifficulty: for a general adult audience. easy: most people know it. medium: people who like
          trivia often know it. hard: mostly enthusiasts of the subject know it.
        - betterTopic: "{NoBetterTopic}" if the question fits its topic, otherwise the topic that fits better.
          If the question has no topic yet, give the topic it fits best; never "{NoBetterTopic}" then.
          Topics: {string.Join(", ", TopicCatalog.LaunchTopics.Select(t => $"{t.Slug} ({t.Name})"))}.
        - issues: every one that applies, or an empty list.
          ambiguous: the wording allows another reading or another right answer.
          timeSensitive: the answer can change over time (records, current office holders, "the newest", "currently").
          culturallyNarrow: it needs knowledge specific to one country or culture that most players won't have.
          unsuitableFor13Plus: the subject or wording isn't suitable for players aged 13 and up.
        - weakDistractors: wrong options that are implausible at a glance or arguably correct, each with a better
          replacement (clearly wrong, but plausible, and in the same style and length as the other options) and a short
          reason. Copy the option text exactly. Leave the list empty for true/false questions and when the options are fine.
        """;

    private static readonly string[] Verdicts = [AnswerAgrees, "disagrees", "unsure"];
    private static readonly string[] Difficulties = ["easy", "medium", "hard"];
    private static readonly string[] IssueNames = ["ambiguous", "timeSensitive", "culturallyNarrow", "unsuitableFor13Plus"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The JSON schema for structured outputs: every object closed, every field required.</summary>
    public static IReadOnlyDictionary<string, JsonElement> Schema { get; } = BuildSchema();

    public static string UserMessage(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        var topic = TopicCatalog.LaunchTopics.FirstOrDefault(t => t.Id == question.TopicId);
        var text = new StringBuilder();
        text.AppendLine(topic is null
            ? "Topic: none yet (choose one in betterTopic)"
            : string.Create(CultureInfo.InvariantCulture, $"Topic: {topic.Slug} ({topic.Name})"));
        text.AppendLine(CultureInfo.InvariantCulture, $"Difficulty as set: {question.Difficulty.ToString().ToLowerInvariant()}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Format: {(question.Type == QuestionType.TrueFalse ? "true/false" : "multiple choice")}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Question: {question.Prompt}");
        text.AppendLine("Options:");
        foreach (var option in question.Options.OrderBy(o => o.SortOrder))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"- {option.Text}{(option.IsCorrect ? "  [marked correct]" : string.Empty)}");
        }

        return text.ToString();
    }

    /// <summary>
    /// Checks Claude's answer against the question. Structured outputs guarantee the shape, not the lengths or that
    /// distractor notes name real options, so those are checked here (PRD §11.4: "validated again on import").
    /// </summary>
    public static EnrichmentParse Parse(string json, Question question, string model, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(question);
        EnrichmentAnswer? answer;
        try
        {
            answer = JsonSerializer.Deserialize<EnrichmentAnswer>(json, Json);
        }
        catch (JsonException ex)
        {
            return EnrichmentParse.Fail($"not valid JSON: {ex.Message}");
        }

        if (answer is null)
        {
            return EnrichmentParse.Fail("empty answer");
        }

        var explanation = (answer.Explanation ?? string.Empty).Trim();
        if (explanation.Length == 0)
        {
            return EnrichmentParse.Fail("no explanation");
        }

        if (explanation.Length > Question.MaxExplanationLength)
        {
            return EnrichmentParse.Fail($"explanation is {explanation.Length} characters, over {Question.MaxExplanationLength}");
        }

        if (!TryParseEnum<AnswerVerdict>(answer.AnswerCheck, out var verdict)
            || !TryParseEnum<Difficulty>(answer.EstimatedDifficulty, out var difficulty))
        {
            return EnrichmentParse.Fail("unknown answer check or difficulty");
        }

        var betterTopic = TopicCatalog.LaunchTopics.FirstOrDefault(t => t.Slug == answer.BetterTopic);
        var issues = new List<QualityIssue>();
        foreach (var name in answer.Issues ?? [])
        {
            if (TryParseEnum<QualityIssue>(name, out var issue) && !issues.Contains(issue))
            {
                issues.Add(issue);
            }
        }

        var wrongOptions = question.Options.Where(o => !o.IsCorrect).Select(o => o.Text.Trim()).ToList();
        var distractors = question.Type == QuestionType.TrueFalse
            ? []
            : (answer.WeakDistractors ?? [])
                .Select(d => (Option: wrongOptions.Find(o => string.Equals(o, d.Option?.Trim(), StringComparison.OrdinalIgnoreCase)), d))
                .Where(x => x.Option is not null
                    && !string.IsNullOrWhiteSpace(x.d.Replacement)
                    && x.d.Replacement.Trim().Length <= QuestionOption.MaxTextLength)
                .Select(x => new DistractorNote
                {
                    Option = x.Option!,
                    Replacement = x.d.Replacement!.Trim(),
                    Reason = (x.d.Reason ?? string.Empty).Trim(),
                })
                .ToList();

        var review = new AiReview
        {
            Model = model,
            ReviewedAt = now,
            Verdict = verdict,
            VerdictReason = (answer.AnswerCheckReason ?? string.Empty).Trim(),
            EstimatedDifficulty = difficulty,
            SuggestedTopicId = betterTopic is not null && betterTopic.Id != question.TopicId ? betterTopic.Id : null,
            Issues = issues,
            WeakDistractors = distractors,
        };
        return new EnrichmentParse(review, explanation, null);
    }

    private static bool TryParseEnum<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum =>
        Enum.TryParse(value, ignoreCase: true, out result) && Enum.IsDefined(result);

    private static Dictionary<string, JsonElement> BuildSchema()
    {
        var stringType = new { type = "string" };
        var schema = new
        {
            type = "object",
            additionalProperties = false,
            required = new[] { "explanation", "answerCheck", "answerCheckReason", "estimatedDifficulty", "betterTopic", "issues", "weakDistractors" },
            properties = new Dictionary<string, object>
            {
                ["explanation"] = stringType,
                ["answerCheck"] = new { type = "string", @enum = Verdicts },
                ["answerCheckReason"] = stringType,
                ["estimatedDifficulty"] = new { type = "string", @enum = Difficulties },
                ["betterTopic"] = new { type = "string", @enum = TopicCatalog.LaunchTopics.Select(t => t.Slug).Prepend(NoBetterTopic).ToArray() },
                ["issues"] = new { type = "array", items = new { type = "string", @enum = IssueNames } },
                ["weakDistractors"] = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        additionalProperties = false,
                        required = new[] { "option", "replacement", "reason" },
                        properties = new { option = stringType, replacement = stringType, reason = stringType },
                    },
                },
            },
        };

        var element = JsonSerializer.SerializeToElement(schema);
        return element.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    }

    private sealed record EnrichmentAnswer(
        string? Explanation,
        string? AnswerCheck,
        string? AnswerCheckReason,
        string? EstimatedDifficulty,
        string? BetterTopic,
        IReadOnlyList<string>? Issues,
        IReadOnlyList<DistractorAnswer>? WeakDistractors);

    private sealed record DistractorAnswer(
        string? Option,
        string? Replacement,
        string? Reason);
}

/// <summary>The parsed answer, or why it was rejected.</summary>
public sealed record EnrichmentParse(AiReview? Review, string? Explanation, string? Error)
{
    public static EnrichmentParse Fail(string error) => new(null, null, error);
}
