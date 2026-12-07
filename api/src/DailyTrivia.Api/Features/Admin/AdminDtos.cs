using DailyTrivia.Domain.Content;

namespace DailyTrivia.Api.Features.Admin;

public enum QuestionSort
{
    /// <summary>Most recently changed first: the question bank.</summary>
    Newest,

    /// <summary>Oldest first: the review queue works through the backlog in order.</summary>
    Oldest,
}

public sealed record AdminOptionDto(int Id, string Text, bool IsCorrect);

/// <summary>A question as the admin sees it, correct answer included.</summary>
public sealed record AdminQuestionDto(
    int Id,
    int TopicId,
    QuestionType Type,
    Difficulty Difficulty,
    string Prompt,
    string Explanation,
    string? SourceUrl,
    ContentOrigin Origin,
    string? Attribution,
    QuestionStatus Status,
    IReadOnlyList<AdminOptionDto> Options,
    DateOnly? ScheduledFor,
    int TimesServed,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AdminQuestionSummaryDto(
    int Id,
    int TopicId,
    QuestionType Type,
    Difficulty Difficulty,
    string Prompt,
    QuestionStatus Status,
    ContentOrigin Origin,
    bool HasExplanation,
    DateTimeOffset UpdatedAt);

public sealed record QuestionPageDto(IReadOnlyList<AdminQuestionSummaryDto> Items, int Total, int Page, int PageSize);

public sealed record SaveOptionRequest(string Text, bool IsCorrect);

/// <summary>The editable fields of a question. Origin, attribution and status are kept as they are.</summary>
public sealed record SaveQuestionRequest(
    int TopicId,
    QuestionType Type,
    Difficulty Difficulty,
    string Prompt,
    string Explanation,
    string? SourceUrl,
    IReadOnlyList<SaveOptionRequest> Options);

public sealed record ChangeStatusRequest(QuestionStatus Status);

/// <summary>Question counts per topic, and how many more days of shared dailies the approved pool can fill.</summary>
public sealed record TopicContentStatsDto(
    int TopicId,
    int Draft,
    int InReview,
    int Approved,
    int Hidden,
    int Archived,
    int DaysOfDailyContent);

/// <param name="BufferAlertDays">Below this many days of daily content a topic needs attention (app_config).</param>
public sealed record ContentStatsDto(IReadOnlyList<TopicContentStatsDto> Topics, int ApprovedTotal, int BufferAlertDays);
