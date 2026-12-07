using DailyTrivia.Domain.Content;

namespace DailyTrivia.Api.Features.Daily;

/// <summary>The player's progress on today's Daily Challenge.</summary>
public enum DailyStatus
{
    NotStarted,
    InProgress,
    Completed,
    Incomplete,
}

public sealed record DailyTodayDto(
    DateOnly LocalDate,
    DailyStatus Status,
    bool HasInterests,
    int QuestionCount,
    int AnsweredCount,
    int Score,
    int CorrectCount,
    int MaxScore);

/// <summary>
/// The question on screen. It carries no hint of the correct answer (PRD FR-D4): options are plain text in the
/// player's shuffled order, and an answer refers to an option by its index in this list.
/// </summary>
public sealed record DailyQuestionDto(
    int SlotIndex,
    int QuestionCount,
    int TopicId,
    Difficulty Difficulty,
    QuestionType Type,
    string Prompt,
    IReadOnlyList<string> Options,
    int TimeLimitMs,
    int RemainingMs);

/// <summary>An answer to the question in <paramref name="SlotIndex"/>; a null option means the timer ran out.</summary>
public sealed record SubmitAnswerRequest(int SlotIndex, int? OptionIndex);

/// <summary>What the app shows after an answer (PRD FR-D6).</summary>
public sealed record AnswerResultDto(
    int SlotIndex,
    bool IsCorrect,
    bool TimedOut,
    int? ChosenOptionIndex,
    int CorrectOptionIndex,
    int Points,
    string Explanation,
    string? SourceUrl,
    int Score,
    bool AttemptFinished);

/// <summary>The results screen (PRD FR-D8). Streak, XP, rank and achievements arrive in later milestones.</summary>
public sealed record DailyResultDto(
    DateOnly LocalDate,
    DailyStatus Status,
    int Score,
    int MaxScore,
    int CorrectCount,
    int QuestionCount,
    int TotalElapsedMs,
    IReadOnlyList<DailyResultSlotDto> Slots);

public sealed record DailyResultSlotDto(
    int SlotIndex,
    int TopicId,
    Difficulty Difficulty,
    string Prompt,
    string CorrectAnswer,
    string? ChosenAnswer,
    bool Answered,
    bool IsCorrect,
    bool TimedOut,
    int? ElapsedMs,
    int Points);
