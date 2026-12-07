using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.ContentPipeline;

namespace DailyTrivia.Api.Tests.Domain;

/// <summary>PRD §11.1 content rules and the Open Trivia DB mapping (§11.4, §11.5).</summary>
public class ContentRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_complete_multiple_choice_question_is_valid_for_approval() =>
        Assert.Empty(QuestionRules.Validate(MultipleChoice(), forApproval: true));

    [Fact]
    public void Approval_needs_an_explanation_but_a_draft_does_not()
    {
        var question = MultipleChoice(explanation: "");

        Assert.Empty(QuestionRules.Validate(question, forApproval: false));
        Assert.Contains("explanation", QuestionRules.Validate(question, forApproval: true).Keys);
    }

    [Fact]
    public void Ai_questions_need_a_source_before_approval()
    {
        var question = MultipleChoice();
        question.Origin = ContentOrigin.Ai;

        Assert.Contains("sourceUrl", QuestionRules.Validate(question, forApproval: true).Keys);

        question.SourceUrl = "https://en.wikipedia.org/wiki/Photosynthesis";
        Assert.Empty(QuestionRules.Validate(question, forApproval: true));
    }

    [Theory]
    [InlineData(new[] { "A", "B", "C" }, 0)]
    [InlineData(new[] { "A", "B", "C", "D" }, -1)]
    [InlineData(new[] { "A", "B", "a", "D" }, 0)]
    [InlineData(new[] { "A", "B", "C", "All of the above" }, 0)]
    [InlineData(new[] { "A", "B", " ", "D" }, 0)]
    public void Broken_options_are_reported(string[] texts, int correctIndex)
    {
        var question = MultipleChoice();
        question.Options = [.. texts.Select((t, i) => new QuestionOption { Text = t, IsCorrect = i == correctIndex, SortOrder = i })];

        Assert.Contains("options", QuestionRules.Validate(question, forApproval: false).Keys);
    }

    [Theory]
    [InlineData("ftp://example.com/file")]
    [InlineData("not a url")]
    public void The_source_must_be_a_web_address(string url)
    {
        var question = MultipleChoice();
        question.SourceUrl = url;

        Assert.Contains("sourceUrl", QuestionRules.Validate(question, forApproval: false).Keys);
    }

    [Fact]
    public void A_multiple_choice_import_becomes_a_draft_with_attribution()
    {
        var source = new OpenTdbQuestion(
            "multiple", "hard", "Geography", "  What is the capital of\n Australia? ", "Canberra", ["Sydney", "Melbourne", "Perth"]);

        var (question, skipReason) = OpenTdbMapping.ToDraft(source, Now);

        Assert.Null(skipReason);
        Assert.NotNull(question);
        Assert.Equal(3, question.TopicId); // geography
        Assert.Equal(Difficulty.Hard, question.Difficulty);
        Assert.Equal("What is the capital of Australia?", question.Prompt);
        Assert.Equal(QuestionStatus.Draft, question.Status);
        Assert.Equal(ContentOrigin.OpenTdb, question.Origin);
        Assert.Equal(OpenTdbMapping.Attribution, question.Attribution);
        Assert.Equal(string.Empty, question.Explanation);
        Assert.Equal("Canberra", Assert.Single(question.Options, o => o.IsCorrect).Text);
        Assert.Equal(4, question.Options.Count);
    }

    [Fact]
    public void A_true_false_import_keeps_true_then_false()
    {
        var source = new OpenTdbQuestion("boolean", "easy", "Animals", "Spiders are insects.", "False", ["True"]);

        var (question, _) = OpenTdbMapping.ToDraft(source, Now);

        Assert.NotNull(question);
        Assert.Equal(QuestionType.TrueFalse, question.Type);
        Assert.Equal(7, question.TopicId); // nature-animals
        Assert.Equal(["True", "False"], question.Options.Select(o => o.Text));
        Assert.True(question.Options[1].IsCorrect);
    }

    [Fact]
    public void Imports_that_break_the_rules_or_fit_no_topic_are_skipped()
    {
        var unmapped = new OpenTdbQuestion("multiple", "easy", "Brain Teasers", "Q?", "A", ["B", "C", "D"]);
        var allOfTheAbove = new OpenTdbQuestion("multiple", "easy", "History", "Q?", "All of the above", ["B", "C", "D"]);

        Assert.Contains("Brain Teasers", OpenTdbMapping.ToDraft(unmapped, Now).SkipReason);
        Assert.Null(OpenTdbMapping.ToDraft(allOfTheAbove, Now).Question);
    }

    [Theory]
    [InlineData("Mythology", 4)] // arts-literature
    [InlineData("Politics", 2)] // history
    [InlineData("General Knowledge", null)] // no topic yet (ADR 0003)
    public void Mythology_politics_and_general_knowledge_are_imported(string category, int? topicId)
    {
        var source = new OpenTdbQuestion("multiple", "medium", category, "Q?", "A", ["B", "C", "D"]);

        var (question, skipReason) = OpenTdbMapping.ToDraft(source, Now);

        Assert.Null(skipReason);
        Assert.Equal(topicId, question!.TopicId);
    }

    [Fact]
    public void A_question_needs_a_topic_before_approval_but_not_as_a_draft()
    {
        var source = new OpenTdbQuestion("multiple", "medium", "General Knowledge", "Q?", "A", ["B", "C", "D"]);
        var question = OpenTdbMapping.ToDraft(source, Now).Question!;
        question.Explanation = "Because.";

        Assert.Empty(QuestionRules.Validate(question, forApproval: false));
        Assert.Equal(["topicId"], QuestionRules.Validate(question, forApproval: true).Keys);
    }

    [Fact]
    public void The_external_id_ignores_case_and_spacing()
    {
        var a = new OpenTdbQuestion("multiple", "easy", "History", "Who  was first?", "Washington", ["A", "B", "C"]);
        var b = new OpenTdbQuestion("multiple", "hard", "History", "WHO WAS FIRST? ", " washington", ["X", "Y", "Z"]);
        var c = new OpenTdbQuestion("multiple", "easy", "History", "Who was first?", "Adams", ["A", "B", "C"]);

        Assert.Equal(OpenTdbMapping.ExternalIdFor(a), OpenTdbMapping.ExternalIdFor(b));
        Assert.NotEqual(OpenTdbMapping.ExternalIdFor(a), OpenTdbMapping.ExternalIdFor(c));
        Assert.True(OpenTdbMapping.ExternalIdFor(a).Length <= 100);
    }

    private static Question MultipleChoice(string explanation = "Plants turn carbon dioxide and water into sugars.") => new()
    {
        TopicId = 1,
        Type = QuestionType.MultipleChoice,
        Difficulty = Difficulty.Easy,
        Prompt = "Which gas do plants take in for photosynthesis?",
        Explanation = explanation,
        Origin = ContentOrigin.Manual,
        Options =
        [
            new() { Text = "Carbon dioxide", IsCorrect = true, SortOrder = 0 },
            new() { Text = "Oxygen", SortOrder = 1 },
            new() { Text = "Nitrogen", SortOrder = 2 },
            new() { Text = "Helium", SortOrder = 3 },
        ],
    };
}
