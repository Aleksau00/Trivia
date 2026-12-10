using System.Text.Json;
using DailyTrivia.Api.Tests.Infrastructure;
using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.ContentPipeline;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DailyTrivia.Api.Tests;

/// <summary>The question file the app ships with, and drafting explanations in Claude Code (PRD §11.2, §11.4, ADR 0004).</summary>
public class QuestionExportTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(QuestionStatus.Approved, null, null, true)]
    [InlineData(QuestionStatus.Draft, null, null, true)]
    [InlineData(QuestionStatus.InReview, AnswerVerdict.Agrees, QualityIssue.CulturallyNarrow, true)]
    [InlineData(QuestionStatus.InReview, AnswerVerdict.Agrees, QualityIssue.TimeSensitive, false)]
    [InlineData(QuestionStatus.InReview, AnswerVerdict.Disagrees, null, false)]
    [InlineData(QuestionStatus.InReview, AnswerVerdict.Unsure, null, false)]
    [InlineData(QuestionStatus.Approved, AnswerVerdict.Disagrees, null, true)] // the curator has decided
    [InlineData(QuestionStatus.Archived, null, null, false)]
    [InlineData(QuestionStatus.Hidden, null, null, false)]
    public void Ships_approved_and_unflagged_questions(
        QuestionStatus status, AnswerVerdict? verdict, QualityIssue? issue, bool ships)
    {
        var question = NewQuestion("Which river flows through Zagreb?", status);
        if (verdict is { } given)
        {
            question.AiReview = new AiReview
            {
                Model = "test",
                Verdict = given,
                VerdictReason = string.Empty,
                Issues = issue is { } flagged ? [flagged] : [],
            };
        }

        Assert.Equal(ships, QuestionRules.ShipsInApp(question));
    }

    [Fact]
    public void A_question_without_a_topic_does_not_ship()
    {
        var question = NewQuestion("Which river flows through Zagreb?", QuestionStatus.Draft);
        question.TopicId = null;

        Assert.False(QuestionRules.ShipsInApp(question));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""[{"explanation": "no id"}]""")]
    [InlineData("not json")]
    public void Rejects_a_malformed_answers_file(string json) =>
        Assert.Throws<FormatException>(() => DraftFile.ReadAnswers(json));

    [Fact]
    public async Task Answers_drafted_in_Claude_Code_are_applied_and_exported()
    {
        factory.SkipIfUnavailable();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sound = NewQuestion("Which river flows through Zagreb?", QuestionStatus.Draft);
        var doubted = NewQuestion("Which river flows through Ljubljana?", QuestionStatus.Draft);
        var archived = NewQuestion("Which river flows through Sofia?", QuestionStatus.Archived);
        db.Questions.AddRange(sound, doubted, archived);
        await db.SaveChangesAsync(Ct);
        var enricher = new QuestionEnricher(db, new NoApiClient(), factory.Clock, NullLogger<QuestionEnricher>.Instance);

        var picked = await enricher.PickForDraftingAsync(new EnrichmentSubmitOptions(Limit: 200), Ct);
        Assert.Contains($"## id {sound.Id}", DraftFile.Questions(picked, "answers.json"), StringComparison.Ordinal);
        Assert.DoesNotContain(picked, q => q.Id == archived.Id);
        db.ChangeTracker.Clear();

        var report = await enricher.ApplyDraftsAsync(
            DraftFile.ReadAnswers($$"""
                [
                  {"id": {{sound.Id}}, "explanation": "The Sava runs through Zagreb.", "answerCheck": "agrees", "estimatedDifficulty": "easy"},
                  {"id": {{doubted.Id}}, "explanation": "Not sure.", "answerCheck": "disagrees", "estimatedDifficulty": "easy"}
                ]
                """),
            Ct);

        Assert.Equal(2, report.Enriched);
        Assert.Equal(1, report.Disagreements);

        var bank = await new QuestionExporter(db).BuildAsync(Ct);
        var exported = Assert.Single(bank.Questions, q => q.Id == sound.Id);
        Assert.Equal("The Sava runs through Zagreb.", exported.Explanation);
        Assert.Equal("Sava", exported.Options[exported.Correct]);
        Assert.DoesNotContain(bank.Questions, q => q.Id == doubted.Id || q.Id == archived.Id);

        using var json = JsonDocument.Parse(QuestionExporter.Serialize(bank));
        Assert.Equal(QuestionExporter.FormatVersion, json.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(8, json.RootElement.GetProperty("topics").GetArrayLength());
        var written = json.RootElement.GetProperty("questions").EnumerateArray()
            .Single(q => q.GetProperty("id").GetInt32() == sound.Id);
        Assert.Equal("multipleChoice", written.GetProperty("type").GetString());
        Assert.Equal("easy", written.GetProperty("difficulty").GetString());
        Assert.Equal(0, written.GetProperty("correct").GetInt32());
    }

    private static Question NewQuestion(string prompt, QuestionStatus status) => new()
    {
        TopicId = 3,
        Type = QuestionType.MultipleChoice,
        Difficulty = Difficulty.Easy,
        Prompt = prompt,
        Explanation = string.Empty,
        Origin = ContentOrigin.Manual,
        Status = status,
        Options =
        [
            new() { Text = "Sava", IsCorrect = true, SortOrder = 0 },
            new() { Text = "Drava", SortOrder = 1 },
            new() { Text = "Una", SortOrder = 2 },
            new() { Text = "Kupa", SortOrder = 3 },
        ],
    };
}
