using System.Globalization;
using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Common;
using DailyTrivia.Api.Features.Daily;
using DailyTrivia.Domain.Configuration;
using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Api.Features.Admin;

/// <summary>The question bank and review actions of the admin app (PRD §11.2, §11.6).</summary>
public static class AdminQuestionEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapAdminQuestionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.Admin)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/questions", ListQuestions)
            .WithName("AdminListQuestions")
            .WithSummary("Lists questions, filtered by topic, difficulty, status, origin and text.");

        group.MapGet("/questions/{id:int}", GetQuestion)
            .WithName("AdminGetQuestion")
            .WithSummary("Returns one question with its correct answer, schedule and usage.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/questions", CreateQuestion)
            .WithName("AdminCreateQuestion")
            .WithSummary("Creates a hand-written question as a draft.");

        group.MapPut("/questions/{id:int}", UpdateQuestion)
            .WithName("AdminUpdateQuestion")
            .WithSummary("Edits a question. A question already played or scheduled keeps its type and option count.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/questions/{id:int}/status", ChangeStatus)
            .WithName("AdminChangeQuestionStatus")
            .WithSummary("Moves a question through the review lifecycle; approval requires a complete question.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/stats", GetStats)
            .WithName("AdminGetContentStats")
            .WithSummary("Counts questions per topic and status, and the days of daily content left per topic.");

        return app;
    }

    private static async Task<Ok<QuestionPageDto>> ListQuestions(
        AppDbContext db,
        int? topicId,
        bool? unassigned,
        EnumQuery<Difficulty>? difficulty,
        [FromQuery] EnumQuery<QuestionStatus>[]? status,
        EnumQuery<ContentOrigin>? origin,
        string? search,
        EnumQuery<QuestionSort>? sort,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        var query = db.Questions.AsNoTracking();
        if (topicId is not null)
        {
            query = query.Where(q => q.TopicId == topicId);
        }

        // Questions still waiting for a topic (ADR 0003).
        if (unassigned == true)
        {
            query = query.Where(q => q.TopicId == null);
        }

        if (difficulty is { Value: var d })
        {
            query = query.Where(q => q.Difficulty == d);
        }

        if (status is { Length: > 0 })
        {
            var statuses = status.Select(s => s.Value).ToList();
            query = query.Where(q => statuses.Contains(q.Status));
        }

        if (origin is { Value: var o })
        {
            query = query.Where(q => q.Origin == o);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + search.Trim().Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal) + "%";
            query = query.Where(q => EF.Functions.ILike(q.Prompt, pattern));
        }

        var size = Math.Clamp(pageSize ?? 25, 1, MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var total = await query.CountAsync(ct);
        var ordered = sort?.Value == QuestionSort.Oldest
            ? query.OrderBy(q => q.CreatedAt).ThenBy(q => q.Id)
            : query.OrderByDescending(q => q.UpdatedAt).ThenByDescending(q => q.Id);

        var items = await ordered
            .Skip((number - 1) * size)
            .Take(size)
            .Select(q => new AdminQuestionSummaryDto(
                q.Id, q.TopicId, q.Type, q.Difficulty, q.Prompt, q.Status, q.Origin, q.Explanation != "", q.UpdatedAt))
            .ToListAsync(ct);

        return TypedResults.Ok(new QuestionPageDto(items, total, number, size));
    }

    private static async Task<Results<Ok<AdminQuestionDto>, ProblemHttpResult>> GetQuestion(
        int id, AppDbContext db, CancellationToken ct)
    {
        var question = await db.Questions.AsNoTracking().Include(q => q.Options).SingleOrDefaultAsync(q => q.Id == id, ct);
        return question is null ? NotFound() : TypedResults.Ok(await ToDtoAsync(db, question, ct));
    }

    private static async Task<Results<Created<AdminQuestionDto>, ValidationProblem>> CreateQuestion(
        SaveQuestionRequest request, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var question = new Question
        {
            Prompt = string.Empty,
            Explanation = string.Empty,
            Origin = ContentOrigin.Manual,
            Status = QuestionStatus.Draft,
            CreatedAt = now,
        };
        Apply(question, request, now);
        question.Options = [.. request.Options.Select((o, i) => NewOption(o, i))];

        var problems = await ValidateAsync(db, question, ct);
        if (problems.Count > 0)
        {
            return TypedResults.ValidationProblem(problems);
        }

        db.Questions.Add(question);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/admin/questions/{question.Id}", await ToDtoAsync(db, question, ct));
    }

    private static async Task<Results<Ok<AdminQuestionDto>, ValidationProblem, ProblemHttpResult>> UpdateQuestion(
        int id, SaveQuestionRequest request, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var question = await db.Questions.Include(q => q.Options).SingleOrDefaultAsync(q => q.Id == id, ct);
        if (question is null)
        {
            return NotFound();
        }

        var options = question.Options.OrderBy(o => o.SortOrder).ToList();
        var shapeChanges = request.Type != question.Type || request.Options.Count != options.Count;
        if (shapeChanges && await IsInUseAsync(db, id, ct))
        {
            // Played attempts store option ids, so a used question's options are edited in place, never replaced.
            return ApiProblems.Create(
                StatusCodes.Status409Conflict,
                "question_in_use",
                "This question has been played or scheduled, so its type and number of options can't change.");
        }

        Apply(question, request, time.GetUtcNow());
        if (shapeChanges)
        {
            db.QuestionOptions.RemoveRange(options);
            question.Options = [.. request.Options.Select((o, i) => NewOption(o, i))];
        }
        else
        {
            for (var i = 0; i < options.Count; i++)
            {
                options[i].Text = request.Options[i].Text.Trim();
                options[i].IsCorrect = request.Options[i].IsCorrect;
            }
        }

        var problems = await ValidateAsync(db, question, ct);
        if (problems.Count > 0)
        {
            return TypedResults.ValidationProblem(problems);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToDtoAsync(db, question, ct));
    }

    private static async Task<Results<Ok<AdminQuestionDto>, ValidationProblem, ProblemHttpResult>> ChangeStatus(
        int id, ChangeStatusRequest request, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var question = await db.Questions.Include(q => q.Options).SingleOrDefaultAsync(q => q.Id == id, ct);
        if (question is null)
        {
            return NotFound();
        }

        if (request.Status == QuestionStatus.Approved)
        {
            var problems = QuestionRules.Validate(question, forApproval: true);
            if (problems.Count > 0)
            {
                return TypedResults.ValidationProblem(problems);
            }
        }

        if (question.Status != request.Status)
        {
            question.Status = request.Status;
            question.UpdatedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(await ToDtoAsync(db, question, ct));
    }

    private static async Task<Ok<ContentStatsDto>> GetStats(AppDbContext db, CancellationToken ct)
    {
        var counts = await db.Questions
            .GroupBy(q => new { q.TopicId, q.Status })
            .Select(g => new { g.Key.TopicId, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        // A topic needs one unscheduled approved question of each difficulty per future day (PRD §11.3).
        var scheduled = DailyComposition.ScheduledQuestionIds(db.DailyTrios);
        var unscheduled = await db.Questions
            .Where(q => q.Status == QuestionStatus.Approved && !scheduled.Contains(q.Id))
            .GroupBy(q => new { q.TopicId, q.Difficulty })
            .Select(g => new { g.Key.TopicId, g.Key.Difficulty, Count = g.Count() })
            .ToListAsync(ct);

        var topics = await db.Topics.AsNoTracking().OrderBy(t => t.SortOrder).Select(t => t.Id).ToListAsync(ct);
        var stats = topics.Select(topicId =>
        {
            int Count(QuestionStatus status) =>
                counts.Where(c => c.TopicId == topicId && c.Status == status).Sum(c => c.Count);
            var days = Enum.GetValues<Difficulty>().Min(d =>
                unscheduled.Where(u => u.TopicId == topicId && u.Difficulty == d).Sum(u => u.Count));
            return new TopicContentStatsDto(
                topicId,
                Count(QuestionStatus.Draft),
                Count(QuestionStatus.InReview),
                Count(QuestionStatus.Approved),
                Count(QuestionStatus.Hidden),
                Count(QuestionStatus.Archived),
                days);
        }).ToList();

        // PRD §11.3: alert below N days of buffer, N from app_config (Appendix B).
        const string alertKey = "content.buffer_alert_days";
        var alertJson = await db.AppSettings.AsNoTracking()
                .Where(s => s.Key == alertKey)
                .Select(s => s.ValueJson)
                .SingleOrDefaultAsync(ct)
            ?? AppSettingDefaults.All.Single(s => s.Key == alertKey).ValueJson;
        var alertDays = int.Parse(alertJson, NumberStyles.Integer, CultureInfo.InvariantCulture);

        var unassigned = counts.Where(c => c.TopicId == null && c.Status is QuestionStatus.Draft or QuestionStatus.InReview).Sum(c => c.Count);
        return TypedResults.Ok(new ContentStatsDto(stats, stats.Sum(s => s.Approved), alertDays, unassigned));
    }

    private static void Apply(Question question, SaveQuestionRequest request, DateTimeOffset now)
    {
        question.TopicId = request.TopicId;
        question.Type = request.Type;
        question.Difficulty = request.Difficulty;
        question.Prompt = (request.Prompt ?? string.Empty).Trim();
        question.Explanation = (request.Explanation ?? string.Empty).Trim();
        question.SourceUrl = string.IsNullOrWhiteSpace(request.SourceUrl) ? null : request.SourceUrl.Trim();
        question.UpdatedAt = now;
    }

    private static QuestionOption NewOption(SaveOptionRequest option, int index) =>
        new() { Text = (option.Text ?? string.Empty).Trim(), IsCorrect = option.IsCorrect, SortOrder = index };

    /// <summary>Approved questions must stay complete; drafts only need a valid shape.</summary>
    private static async Task<Dictionary<string, string[]>> ValidateAsync(AppDbContext db, Question question, CancellationToken ct)
    {
        var problems = QuestionRules.Validate(question, forApproval: question.Status == QuestionStatus.Approved);
        if (question.TopicId is not null && !await db.Topics.AnyAsync(t => t.Id == question.TopicId, ct))
        {
            problems["topicId"] = ["Unknown topic."];
        }

        return problems;
    }

    private static async Task<bool> IsInUseAsync(AppDbContext db, int questionId, CancellationToken ct) =>
        await db.DailyAttemptSlots.AnyAsync(s => s.QuestionId == questionId, ct)
        || await DailyComposition.ScheduledQuestionIds(db.DailyTrios).ContainsAsync(questionId, ct);

    private static async Task<AdminQuestionDto> ToDtoAsync(AppDbContext db, Question question, CancellationToken ct)
    {
        var id = question.Id;
        var scheduledFor = await db.DailyTrios
            .Where(t => t.EasyQuestionId == id || t.MediumQuestionId == id || t.HardQuestionId == id)
            .Select(t => (DateOnly?)t.Date)
            .FirstOrDefaultAsync(ct);
        var timesServed = await db.DailyAttemptSlots.CountAsync(s => s.QuestionId == id, ct);

        return new AdminQuestionDto(
            question.Id,
            question.TopicId,
            question.Type,
            question.Difficulty,
            question.Prompt,
            question.Explanation,
            question.SourceUrl,
            question.Origin,
            question.Attribution,
            question.Status,
            [.. question.Options.OrderBy(o => o.SortOrder).Select(o => new AdminOptionDto(o.Id, o.Text, o.IsCorrect))],
            scheduledFor,
            timesServed,
            question.CreatedAt,
            question.UpdatedAt,
            question.AiReview is { } review
                ? new AiReviewDto(
                    review.Model,
                    review.ReviewedAt,
                    review.ExplanationDrafted,
                    review.Verdict,
                    review.VerdictReason,
                    review.EstimatedDifficulty,
                    review.SuggestedTopicId,
                    review.TopicAssigned,
                    review.Issues,
                    [.. review.WeakDistractors.Select(d => new DistractorNoteDto(d.Option, d.Replacement, d.Reason))])
                : null);
    }

    private static ProblemHttpResult NotFound() =>
        ApiProblems.Create(StatusCodes.Status404NotFound, "question_not_found", "No question has this id.");
}
