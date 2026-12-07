using System.Text.Json;
using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.ContentPipeline;

namespace DailyTrivia.Api.Tests.Domain;

/// <summary>The enrichment prompt, its schema and how Claude's answer is checked on import (PRD §11.4 step 2).</summary>
public class EnrichmentPromptTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_schema_closes_every_object_and_requires_every_field()
    {
        // Structured outputs require additionalProperties: false on every object.
        var schema = JsonSerializer.SerializeToElement(EnrichmentPrompt.Schema);

        AssertClosed(schema);
        Assert.Contains("none", schema.GetProperty("properties").GetProperty("betterTopic").GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public void The_prompt_marks_the_correct_option()
    {
        var text = EnrichmentPrompt.UserMessage(Belgrade());

        Assert.Contains("Topic: geography (Geography)", text, StringComparison.Ordinal);
        Assert.Contains("- Danube  [marked correct]", text, StringComparison.Ordinal);
        Assert.Contains("- Rhine\n", text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_good_answer_becomes_a_review_with_an_explanation()
    {
        var json = Answer(
            betterTopic: "history",
            issues: ["timeSensitive", "timeSensitive", "notAnIssue"],
            distractors: [("rhine ", "Sava", "Too far west to be plausible."), ("Amazon", "Tisa", "Not an option.")]);

        var parsed = EnrichmentPrompt.Parse(json, Belgrade(), "claude-opus-5-5", Now);

        Assert.Null(parsed.Error);
        Assert.Equal("The Danube flows through Belgrade, where the Sava joins it.", parsed.Explanation);
        var review = parsed.Review!;
        Assert.Equal(AnswerVerdict.Agrees, review.Verdict);
        Assert.Equal(Difficulty.Easy, review.EstimatedDifficulty);
        Assert.Equal(2, review.SuggestedTopicId);
        Assert.Equal([QualityIssue.TimeSensitive], review.Issues);
        // Only notes about real wrong options survive, with the option's own text.
        var note = Assert.Single(review.WeakDistractors);
        Assert.Equal("Rhine", note.Option);
        Assert.Equal("Sava", note.Replacement);
    }

    [Fact]
    public void Suggesting_the_current_topic_means_no_suggestion()
    {
        var parsed = EnrichmentPrompt.Parse(Answer(betterTopic: "geography"), Belgrade(), "m", Now);

        Assert.Null(parsed.Review!.SuggestedTopicId);
    }

    [Fact]
    public void True_false_questions_keep_no_distractor_notes()
    {
        var question = Belgrade();
        question.Type = QuestionType.TrueFalse;

        var parsed = EnrichmentPrompt.Parse(Answer(distractors: [("Rhine", "Sava", "x")]), question, "m", Now);

        Assert.Empty(parsed.Review!.WeakDistractors);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"explanation":""}""")]
    public void A_broken_answer_is_rejected(string json)
    {
        var parsed = EnrichmentPrompt.Parse(json, Belgrade(), "m", Now);

        Assert.Null(parsed.Review);
        Assert.NotNull(parsed.Error);
    }

    [Fact]
    public void An_explanation_over_280_characters_is_rejected()
    {
        var parsed = EnrichmentPrompt.Parse(Answer(explanation: new string('x', 281)), Belgrade(), "m", Now);

        Assert.Null(parsed.Review);
        Assert.Contains("281", parsed.Error, StringComparison.Ordinal);
    }

    internal static string Answer(
        string explanation = "The Danube flows through Belgrade, where the Sava joins it.",
        string answerCheck = "agrees",
        string betterTopic = "none",
        string[]? issues = null,
        (string Option, string Replacement, string Reason)[]? distractors = null) =>
        JsonSerializer.Serialize(new
        {
            explanation,
            answerCheck,
            answerCheckReason = "Belgrade sits where the Sava meets the Danube.",
            estimatedDifficulty = "easy",
            betterTopic,
            issues = issues ?? [],
            weakDistractors = (distractors ?? []).Select(d => new { option = d.Option, replacement = d.Replacement, reason = d.Reason }),
        });

    private static Question Belgrade() => new()
    {
        Id = 7,
        TopicId = 3,
        Type = QuestionType.MultipleChoice,
        Difficulty = Difficulty.Medium,
        Prompt = "Which river flows through Belgrade?",
        Explanation = string.Empty,
        Options =
        [
            new() { Text = "Danube", IsCorrect = true, SortOrder = 0 },
            new() { Text = "Rhine", SortOrder = 1 },
            new() { Text = "Seine", SortOrder = 2 },
            new() { Text = "Volga", SortOrder = 3 },
        ],
    };

    private static void AssertClosed(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (node.TryGetProperty("type", out var type) && type.GetString() == "object")
        {
            Assert.False(node.GetProperty("additionalProperties").GetBoolean());
            var names = node.GetProperty("properties").EnumerateObject().Select(p => p.Name).Order();
            Assert.Equal(names, node.GetProperty("required").EnumerateArray().Select(e => e.GetString()!).Order());
        }

        foreach (var child in node.EnumerateObject())
        {
            AssertClosed(child.Value);
        }
    }
}
