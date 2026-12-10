using System.Text.RegularExpressions;

namespace DailyTrivia.Domain.Content;

/// <summary>Content rules for a question (PRD §11.1), shared by the admin API and the import pipeline.</summary>
public static partial class QuestionRules
{
    public const int MaxSourceUrlLength = 500;

    /// <summary>Flags from Claude's check that keep an unreviewed question out of the app.</summary>
    private static readonly QualityIssue[] KeptOutIssues =
        [QualityIssue.Ambiguous, QualityIssue.TimeSensitive, QualityIssue.UnsuitableFor13Plus];

    /// <summary>
    /// Whether a question is exported into the app (PRD §11.2): it has a topic and follows the format rules, and it is
    /// either approved, or unreviewed and not doubted or flagged by Claude. Review is optional because it spoils the
    /// question for the only player (ADR 0004).
    /// </summary>
    public static bool ShipsInApp(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (question.TopicId is null || Validate(question, forApproval: false).Count > 0)
        {
            return false;
        }

        return question.Status switch
        {
            QuestionStatus.Approved => true,
            QuestionStatus.Draft or QuestionStatus.InReview => question.AiReview is not { } review
                || (review.Verdict == AnswerVerdict.Agrees && !review.Issues.Intersect(KeptOutIssues).Any()),
            _ => false,
        };
    }

    /// <summary>
    /// Checks a question and returns problems keyed by field (topicId, prompt, options, explanation, sourceUrl); empty when valid.
    /// Drafts may lack an explanation; approval (<paramref name="forApproval"/>) needs everything a player will see.
    /// </summary>
    public static Dictionary<string, string[]> Validate(Question question, bool forApproval)
    {
        ArgumentNullException.ThrowIfNull(question);
        var problems = new Dictionary<string, List<string>>();
        void Add(string field, string message)
        {
            if (!problems.TryGetValue(field, out var list))
            {
                problems[field] = list = [];
            }

            list.Add(message);
        }

        if (forApproval && question.TopicId is null)
        {
            Add("topicId", "Choose a topic before approving.");
        }

        if (string.IsNullOrWhiteSpace(question.Prompt))
        {
            Add("prompt", "The question text is required.");
        }
        else if (question.Prompt.Length > Question.MaxPromptLength)
        {
            Add("prompt", $"The question text is longer than {Question.MaxPromptLength} characters.");
        }

        var options = question.Options;
        var expectedCount = question.Type == QuestionType.TrueFalse ? 2 : 4;
        if (options.Count != expectedCount)
        {
            Add("options", question.Type == QuestionType.TrueFalse
                ? "A true/false question has exactly 2 options."
                : "A multiple-choice question has exactly 4 options.");
        }

        if (options.Count(o => o.IsCorrect) != 1)
        {
            Add("options", "Exactly one option must be marked correct.");
        }

        if (options.Any(o => string.IsNullOrWhiteSpace(o.Text)))
        {
            Add("options", "Options can't be empty.");
        }

        if (options.Any(o => o.Text.Length > QuestionOption.MaxTextLength))
        {
            Add("options", $"Options can be at most {QuestionOption.MaxTextLength} characters.");
        }

        if (options.Select(o => o.Text.Trim().ToUpperInvariant()).Distinct().Count() != options.Count)
        {
            Add("options", "Options must all be different.");
        }

        if (options.Any(o => AllOrNoneOfTheAbove().IsMatch(o.Text)))
        {
            Add("options", "\"All/none of the above\" options are not allowed.");
        }

        if (question.Explanation.Length > Question.MaxExplanationLength)
        {
            Add("explanation", $"The explanation is longer than {Question.MaxExplanationLength} characters.");
        }
        else if (forApproval && string.IsNullOrWhiteSpace(question.Explanation))
        {
            Add("explanation", "An explanation is required before approval.");
        }

        if (!string.IsNullOrWhiteSpace(question.SourceUrl)
            && (question.SourceUrl.Length > MaxSourceUrlLength
                || !Uri.TryCreate(question.SourceUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
        {
            Add("sourceUrl", "The source must be a web address (http or https).");
        }
        else if (forApproval && question.Origin == ContentOrigin.Ai && string.IsNullOrWhiteSpace(question.SourceUrl))
        {
            Add("sourceUrl", "AI-generated questions need a source before approval.");
        }

        return problems.ToDictionary(p => p.Key, p => p.Value.ToArray());
    }

    [GeneratedRegex(@"\b(all|none|both|neither)\s+of\s+the\s+above\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AllOrNoneOfTheAbove();
}
