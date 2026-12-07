using System.Security.Claims;
using DailyTrivia.Api.Common;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Daily;
using DailyTrivia.Domain.Players;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Api.Features.Daily;

public static class DailyEndpoints
{
    public static IEndpointRouteBuilder MapDailyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/daily").WithTags("Daily").RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/today", GetToday)
            .WithName("GetDailyToday")
            .WithSummary("Returns the status of the player's Daily Challenge for their current local date.");

        group.MapPost("/today/start", StartToday)
            .WithName("StartDaily")
            .WithSummary("Composes today's 5 questions on first call (PRD FR-D2); later calls return the same attempt.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/today/question", GetQuestion)
            .WithName("GetDailyQuestion")
            .WithSummary("Delivers the current question and starts its server-side clock (PRD FR-D4, FR-D5).")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/today/answer", SubmitAnswer)
            .WithName("SubmitDailyAnswer")
            .WithSummary("Scores an answer to the current question; repeating a submitted answer returns the same result.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{date}/result", GetResult)
            .WithName("GetDailyResult")
            .WithSummary("Returns the results of the player's finished Daily Challenge for a local date (PRD FR-D8).")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Results<Ok<DailyTodayDto>, ProblemHttpResult>> GetToday(
        ClaimsPrincipal principal, AppDbContext db, GameSettingsProvider settingsProvider, TimeProvider time, CancellationToken ct)
    {
        var day = await LoadDayAsync(principal, db, time, ct);
        if (day is null)
        {
            return ApiProblems.UnknownUser();
        }

        var settings = await settingsProvider.GetAsync(ct);
        return await RetryOnConflictAsync(db, async () =>
        {
            var attempt = await LoadAttemptAsync(db, day, ct);
            if (attempt is not null && ExpireOverdue(attempt, settings, day.Now))
            {
                await db.SaveChangesAsync(ct);
            }

            return TypedResults.Ok(ToTodayDto(day, attempt, settings));
        });
    }

    private static async Task<Results<Ok<DailyTodayDto>, ProblemHttpResult>> StartToday(
        ClaimsPrincipal principal,
        AppDbContext db,
        DailyComposition composition,
        GameSettingsProvider settingsProvider,
        TimeProvider time,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        var day = await LoadDayAsync(principal, db, time, ct);
        if (day is null)
        {
            return ApiProblems.UnknownUser();
        }

        var settings = await settingsProvider.GetAsync(ct);
        var attempt = await LoadAttemptAsync(db, day, ct);
        if (attempt is not null)
        {
            return TypedResults.Ok(ToTodayDto(day, attempt, settings));
        }

        if (day.User.InterestTopicIds.Count == 0)
        {
            return ApiProblems.Create(
                StatusCodes.Status409Conflict, "interests_required", "Pick at least one topic before playing.");
        }

        try
        {
            attempt = await composition.ComposeAsync(day.User, day.Today, ct);
            db.DailyAttempts.Add(attempt);
            await db.SaveChangesAsync(ct);
        }
        catch (ContentUnavailableException ex)
        {
            loggers.CreateLogger("DailyTrivia.Api.Daily").LogError(ex, "Could not compose a daily for {Date}.", day.Today);
            return ApiProblems.Create(
                StatusCodes.Status503ServiceUnavailable,
                "daily_unavailable",
                "Today's questions are not ready yet. Please try again later.");
        }
        catch (DbUpdateException ex) when (DailyComposition.IsUniqueViolation(ex))
        {
            // A parallel request (e.g. a double tap) started the attempt first; return that one.
            db.ChangeTracker.Clear();
            attempt = await LoadAttemptAsync(db, day, ct);
        }

        return TypedResults.Ok(ToTodayDto(day, attempt, settings));
    }

    private static async Task<Results<Ok<DailyQuestionDto>, ProblemHttpResult>> GetQuestion(
        ClaimsPrincipal principal, AppDbContext db, GameSettingsProvider settingsProvider, TimeProvider time, CancellationToken ct)
    {
        var day = await LoadDayAsync(principal, db, time, ct);
        if (day is null)
        {
            return ApiProblems.UnknownUser();
        }

        var settings = await settingsProvider.GetAsync(ct);
        return await RetryOnConflictAsync<Results<Ok<DailyQuestionDto>, ProblemHttpResult>>(db, async () =>
        {
            var attempt = await LoadAttemptAsync(db, day, ct);
            if (attempt is null)
            {
                return NotStarted();
            }

            var changed = ExpireOverdue(attempt, settings, day.Now);
            var slot = attempt.Status == DailyAttemptStatus.InProgress ? attempt.CurrentSlot : null;
            if (slot is not null && slot.DeliveredAt is null)
            {
                // The clock starts now; fetching the question again later never restarts it (FR-D7).
                slot.DeliveredAt = day.Now;
                changed = true;
            }

            if (changed)
            {
                await db.SaveChangesAsync(ct);
            }

            if (slot is null)
            {
                return Finished();
            }

            var question = await LoadQuestionAsync(db, slot.QuestionId, ct);
            var remaining = settings.TimeLimit - (day.Now - slot.DeliveredAt!.Value);
            return TypedResults.Ok(new DailyQuestionDto(
                slot.SlotIndex,
                attempt.Slots.Count,
                slot.TopicId,
                slot.Difficulty,
                question.Type,
                question.Prompt,
                [.. slot.OptionOrder.Select(id => question.Options.Single(o => o.Id == id).Text)],
                (int)settings.TimeLimit.TotalMilliseconds,
                (int)Math.Max(0, remaining.TotalMilliseconds)));
        });
    }

    private static async Task<Results<Ok<AnswerResultDto>, ValidationProblem, ProblemHttpResult>> SubmitAnswer(
        SubmitAnswerRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        GameSettingsProvider settingsProvider,
        TimeProvider time,
        CancellationToken ct)
    {
        if (request.SlotIndex is < 0 or >= DailyComposer.SlotCount)
        {
            return InvalidAnswer("slotIndex", "The slot index is out of range.");
        }

        var day = await LoadDayAsync(principal, db, time, ct);
        if (day is null)
        {
            return ApiProblems.UnknownUser();
        }

        var settings = await settingsProvider.GetAsync(ct);
        return await RetryOnConflictAsync<Results<Ok<AnswerResultDto>, ValidationProblem, ProblemHttpResult>>(db, async () =>
        {
            var attempt = await LoadAttemptAsync(db, day, ct);
            if (attempt is null)
            {
                return NotStarted();
            }

            var slot = attempt.Slots.Single(s => s.SlotIndex == request.SlotIndex);
            var question = await LoadQuestionAsync(db, slot.QuestionId, ct);
            if (slot.AnsweredAt is not null)
            {
                return TypedResults.Ok(ToAnswerResult(attempt, slot, question));
            }

            if (attempt.Status != DailyAttemptStatus.InProgress)
            {
                return Finished();
            }

            if (slot.DeliveredAt is null || !ReferenceEquals(slot, attempt.CurrentSlot))
            {
                return ApiProblems.Create(
                    StatusCodes.Status409Conflict, "question_not_delivered", "This question has not been delivered yet.");
            }

            int? optionId = null;
            if (request.OptionIndex is { } index)
            {
                if (index < 0 || index >= slot.OptionOrder.Count)
                {
                    return InvalidAnswer("optionIndex", "The option index is out of range.");
                }

                optionId = slot.OptionOrder[index];
            }

            var isCorrect = optionId is not null && question.Options.Single(o => o.Id == optionId).IsCorrect;
            attempt.RecordAnswer(slot, optionId, isCorrect, day.Now, settings);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(ToAnswerResult(attempt, slot, question));
        });
    }

    private static async Task<Results<Ok<DailyResultDto>, ProblemHttpResult>> GetResult(
        DateOnly date,
        ClaimsPrincipal principal,
        AppDbContext db,
        GameSettingsProvider settingsProvider,
        TimeProvider time,
        CancellationToken ct)
    {
        var day = await LoadDayAsync(principal, db, time, ct);
        if (day is null)
        {
            return ApiProblems.UnknownUser();
        }

        var attempt = await db.DailyAttempts.AsNoTracking().Include(a => a.Slots)
            .SingleOrDefaultAsync(a => a.UserId == day.User.Id && a.LocalDate == date, ct);
        if (attempt is null)
        {
            return ApiProblems.Create(StatusCodes.Status404NotFound, "daily_not_found", "No Daily Challenge was played on this date.");
        }

        if (attempt.Status == DailyAttemptStatus.InProgress)
        {
            return ApiProblems.Create(
                StatusCodes.Status409Conflict, "daily_in_progress", "Finish the Daily Challenge to see the results.");
        }

        var questionIds = attempt.Slots.Select(s => s.QuestionId).ToList();
        var questions = await db.Questions.AsNoTracking().Include(q => q.Options)
            .Where(q => questionIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);
        var settings = await settingsProvider.GetAsync(ct);

        return TypedResults.Ok(new DailyResultDto(
            attempt.LocalDate,
            ToStatus(attempt),
            attempt.Score,
            DailyScoring.MaxScore(settings),
            attempt.CorrectCount,
            attempt.Slots.Count,
            attempt.TotalElapsedMs,
            [
                .. attempt.Slots.OrderBy(s => s.SlotIndex).Select(s =>
                {
                    var question = questions[s.QuestionId];
                    return new DailyResultSlotDto(
                        s.SlotIndex,
                        s.TopicId,
                        s.Difficulty,
                        question.Prompt,
                        question.Options.Single(o => o.IsCorrect).Text,
                        question.Options.SingleOrDefault(o => o.Id == s.ChosenOptionId)?.Text,
                        s.AnsweredAt is not null,
                        s.IsCorrect == true,
                        s.TimedOut,
                        s.ElapsedMs,
                        s.Points);
                }),
            ]));
    }

    private sealed record PlayerDay(User User, DateOnly Today, DateTimeOffset Now);

    private static async Task<PlayerDay?> LoadDayAsync(
        ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var user = await db.FindCurrentUserAsync(principal, ct);
        if (user is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        var today = PlayerClock.LocalDate(now, user.TimeZoneId);

        // FR-D7: a challenge still unfinished when its local date ended is finalized as incomplete.
        await db.DailyAttempts
            .Where(a => a.UserId == user.Id && a.LocalDate < today && a.Status == DailyAttemptStatus.InProgress)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, DailyAttemptStatus.Incomplete), ct);

        return new PlayerDay(user, today, now);
    }

    private static Task<DailyAttempt?> LoadAttemptAsync(AppDbContext db, PlayerDay day, CancellationToken ct) =>
        db.DailyAttempts.Include(a => a.Slots)
            .SingleOrDefaultAsync(a => a.UserId == day.User.Id && a.LocalDate == day.Today, ct);

    private static Task<Question> LoadQuestionAsync(AppDbContext db, int questionId, CancellationToken ct) =>
        db.Questions.AsNoTracking().Include(q => q.Options).SingleAsync(q => q.Id == questionId, ct);

    /// <summary>
    /// FR-D7: a delivered question whose clock ran out (e.g. the app was closed) is recorded as a timeout,
    /// so the player continues with the next question. Returns true when anything changed.
    /// </summary>
    private static bool ExpireOverdue(DailyAttempt attempt, GameSettings settings, DateTimeOffset now)
    {
        var changed = false;
        while (attempt.Status == DailyAttemptStatus.InProgress
            && attempt.CurrentSlot is { DeliveredAt: { } deliveredAt } slot
            && now - deliveredAt > settings.Deadline)
        {
            attempt.RecordAnswer(slot, optionId: null, isCorrect: false, now, settings);
            changed = true;
        }

        return changed;
    }

    /// <summary>Two requests for the same slot (a retry, a double tap) can race; the loser re-reads and answers from the saved state.</summary>
    private static async Task<T> RetryOnConflictAsync<T>(AppDbContext db, Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return await action();
        }
    }

    private static AnswerResultDto ToAnswerResult(DailyAttempt attempt, DailyAttemptSlot slot, Question question)
    {
        var correctId = question.Options.Single(o => o.IsCorrect).Id;
        return new AnswerResultDto(
            slot.SlotIndex,
            slot.IsCorrect == true,
            slot.TimedOut,
            slot.ChosenOptionId is { } chosen ? slot.OptionOrder.IndexOf(chosen) : null,
            slot.OptionOrder.IndexOf(correctId),
            slot.Points,
            question.Explanation,
            question.SourceUrl,
            attempt.Score,
            attempt.Status != DailyAttemptStatus.InProgress);
    }

    private static DailyTodayDto ToTodayDto(PlayerDay day, DailyAttempt? attempt, GameSettings settings) => new(
        day.Today,
        attempt is null ? DailyStatus.NotStarted : ToStatus(attempt),
        day.User.InterestTopicIds.Count > 0,
        DailyComposer.SlotCount,
        attempt?.Slots.Count(s => s.AnsweredAt is not null) ?? 0,
        attempt?.Score ?? 0,
        attempt?.CorrectCount ?? 0,
        DailyScoring.MaxScore(settings));

    private static DailyStatus ToStatus(DailyAttempt attempt) => attempt.Status switch
    {
        DailyAttemptStatus.InProgress => DailyStatus.InProgress,
        DailyAttemptStatus.Completed => DailyStatus.Completed,
        DailyAttemptStatus.Incomplete => DailyStatus.Incomplete,
        _ => throw new ArgumentOutOfRangeException(nameof(attempt), attempt.Status, null),
    };

    private static ProblemHttpResult NotStarted() => ApiProblems.Create(
        StatusCodes.Status409Conflict, "daily_not_started", "Start today's Daily Challenge first.");

    private static ProblemHttpResult Finished() => ApiProblems.Create(
        StatusCodes.Status409Conflict, "daily_finished", "Today's Daily Challenge is already finished.");

    private static ValidationProblem InvalidAnswer(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
