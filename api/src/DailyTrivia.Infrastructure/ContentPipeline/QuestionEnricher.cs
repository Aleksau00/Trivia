using System.Globalization;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <param name="Limit">Most questions per batch. The PRD's pilot is 50 questions (§11.4 price reference).</param>
/// <param name="Topics">Topic slugs to take questions from, or <see cref="UnassignedTopic"/>; every topic when null or empty.</param>
public sealed record EnrichmentSubmitOptions(
    int Limit = 50,
    string Model = EnrichmentSettings.DefaultModel,
    string Effort = EnrichmentSettings.DefaultEffort,
    int MaxTokens = EnrichmentSettings.DefaultMaxTokens,
    bool DryRun = false,
    IReadOnlyList<string>? Topics = null)
{
    /// <summary>The most questions one run may send: a mistaken run stays cheap.</summary>
    public const int MaxLimit = 200;

    /// <summary>Stands for the questions that have no topic yet (ADR 0003).</summary>
    public const string UnassignedTopic = "unassigned";

    public static bool IsKnownTopic(string slug) =>
        slug == UnassignedTopic || TopicCatalog.LaunchTopics.Any(t => t.Slug == slug);
}

/// <param name="Declined">True when the curator said no at the confirmation prompt; nothing was sent.</param>
/// <param name="Result">In instant mode, what was applied; null for a batch, which 'collect' applies later.</param>
public sealed record EnrichmentSubmitReport(
    int Selected,
    string? BatchId,
    string? SamplePrompt,
    EnrichmentEstimate? Estimate,
    bool Declined,
    EnrichmentCollectReport? Result = null);

public sealed record EnrichmentCollectReport(
    string BatchId,
    BatchProgress Progress,
    bool Collected,
    int Enriched,
    int Disagreements,
    IReadOnlyDictionary<BatchItemOutcome, int> Failures,
    int Rejected,
    long InputTokens,
    long OutputTokens);

/// <summary>
/// AI enrichment (PRD §11.4 step 2). <see cref="SubmitAsync"/> sends questions that have no explanation to the Message
/// Batches API; <see cref="CollectAsync"/> applies finished batches: the drafted explanation plus Claude's notes, and moves
/// drafts to "in review". <see cref="RunNowAsync"/> does both at once without the batch queue, at the standard price
/// (ADR 0002). Failed items are left as they were, so the next run picks them up again.
/// <see cref="PickForDraftingAsync"/> and <see cref="ApplyDraftsAsync"/> do the same work with answers written in
/// Claude Code, which costs nothing extra (ADR 0004).
/// </summary>
public sealed partial class QuestionEnricher(
    AppDbContext db,
    IEnrichmentBatchClient client,
    TimeProvider time,
    ILogger<QuestionEnricher> logger)
{
    private const string CustomIdPrefix = "q-";
    private const string InstantRunPrefix = "now-";

    /// <summary>The model name recorded on notes written in Claude Code.</summary>
    public const string ClaudeCodeModel = "claude-code";

    /// <summary>Requests in flight at once in instant mode: quick, but gentle on a new account's per-minute limits.</summary>
    private const int InstantParallelism = 4;

    /// <summary>When this many requests fail before any succeeds (no credit, a bad key), the rest would fail too: stop.</summary>
    private const int InstantFailFast = 3;

    /// <param name="confirm">Asked with the cost estimate before anything is sent; returning false sends nothing.</param>
    public async Task<EnrichmentSubmitReport> SubmitAsync(
        EnrichmentSubmitOptions options,
        TokenPrices prices,
        Func<EnrichmentEstimate, Task<bool>>? confirm,
        CancellationToken ct)
    {
        var (plan, early) = await PrepareAsync(options, prices, confirm, ct);
        if (plan is null)
        {
            return early!;
        }

        var (questions, requests, settings, estimate) = plan;
        var batchId = await client.SubmitAsync(requests, settings, ct);
        db.ContentBatches.Add(new ContentBatch
        {
            Kind = ContentBatchKind.Enrichment,
            Status = ContentBatchStatus.Submitted,
            ProviderBatchId = batchId,
            Model = settings.Model,
            Effort = settings.Effort,
            QuestionIds = [.. questions.Select(q => q.Id)],
            CreatedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
        LogSubmitted(logger, batchId, questions.Count);
        return new EnrichmentSubmitReport(questions.Count, batchId, null, estimate, false);
    }

    /// <summary>
    /// Instant mode: sends the questions one by one, a few at a time, and saves each answer as it arrives, so stopping
    /// part-way keeps what was paid for. It is recorded as a content batch for the token totals.
    /// </summary>
    /// <param name="confirm">Asked with the cost estimate before anything is sent; returning false sends nothing.</param>
    /// <param name="progress">Told how many questions have been answered so far.</param>
    public async Task<EnrichmentSubmitReport> RunNowAsync(
        EnrichmentSubmitOptions options,
        TokenPrices prices,
        Func<EnrichmentEstimate, Task<bool>>? confirm,
        IProgress<int>? progress,
        CancellationToken ct)
    {
        var (plan, early) = await PrepareAsync(options, prices, confirm, ct);
        if (plan is null)
        {
            return early!;
        }

        var (selected, requests, settings, estimate) = plan;
        var now = time.GetUtcNow();
        var batch = new ContentBatch
        {
            Kind = ContentBatchKind.Enrichment,
            Status = ContentBatchStatus.Collected, // never waits for 'collect'
            ProviderBatchId = InstantRunPrefix + Guid.NewGuid().ToString("N"),
            Model = settings.Model,
            Effort = settings.Effort,
            QuestionIds = [.. selected.Select(q => q.Id)],
            CreatedAt = now,
        };
        db.ContentBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        var questions = await db.Questions
            .Include(q => q.Options)
            .Where(q => batch.QuestionIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);
        var tally = new Tally();

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var gate = new SemaphoreSlim(InstantParallelism);
        var sends = requests.Select(async request =>
        {
            await gate.WaitAsync(stop.Token);
            try
            {
                return await client.SendAsync(request, settings, stop.Token);
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        var answered = 0;
        var stoppedEarly = false;
        await foreach (var send in Task.WhenEach(sends))
        {
            if (send.IsCanceled && stop.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                continue; // left unsent after the fail-fast stop
            }

            var result = await send;
            Apply(result, questions, batch.Model, time.GetUtcNow(), tally);
            batch.Succeeded = tally.Enriched;
            batch.Failed = tally.Failed;
            batch.InputTokens = tally.InputTokens;
            batch.OutputTokens = tally.OutputTokens;
            await db.SaveChangesAsync(ct);
            progress?.Report(++answered);

            if (!stoppedEarly && tally.Enriched == 0 && tally.Failures.GetValueOrDefault(BatchItemOutcome.Errored) >= InstantFailFast)
            {
                stoppedEarly = true;
                await stop.CancelAsync();
            }
        }

        batch.CollectedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        LogRanNow(logger, batch.ProviderBatchId, tally.Enriched, requests.Count);
        var progressNow = new BatchProgress(true, 0, tally.Enriched, tally.Failed, 0, requests.Count - answered);
        return new EnrichmentSubmitReport(selected.Count, batch.ProviderBatchId, null, estimate, false, tally.Report(batch.ProviderBatchId, progressNow));
    }

    /// <summary>Picks the questions to draft in Claude Code, the same way as for a batch.</summary>
    public async Task<IReadOnlyList<Question>> PickForDraftingAsync(EnrichmentSubmitOptions options, CancellationToken ct) =>
        await SelectAsync(options, ct);

    /// <summary>Applies answers written in Claude Code, with the same checks as the API's answers.</summary>
    /// <param name="answers">Each answer's JSON, keyed by question id.</param>
    public async Task<EnrichmentCollectReport> ApplyDraftsAsync(IReadOnlyDictionary<int, string> answers, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(answers);
        var ids = answers.Keys.ToList();
        var questions = await db.Questions
            .Include(q => q.Options)
            .Where(q => ids.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);

        var now = time.GetUtcNow();
        var tally = new Tally();
        foreach (var (id, json) in answers)
        {
            var customId = CustomIdPrefix + id.ToString(CultureInfo.InvariantCulture);
            Apply(new BatchItemResult(customId, BatchItemOutcome.Succeeded, json, 0, 0, null), questions, ClaudeCodeModel, now, tally);
        }

        await db.SaveChangesAsync(ct);
        return tally.Report(ClaudeCodeModel, new BatchProgress(true, 0, tally.Enriched, tally.Failed, 0, 0));
    }

    /// <summary>Checks every submitted batch and applies the ones that have finished.</summary>
    public async Task<IReadOnlyList<EnrichmentCollectReport>> CollectAsync(CancellationToken ct)
    {
        var batches = await db.ContentBatches
            .Where(b => b.Kind == ContentBatchKind.Enrichment && b.Status == ContentBatchStatus.Submitted)
            .OrderBy(b => b.Id)
            .ToListAsync(ct);

        var reports = new List<EnrichmentCollectReport>();
        foreach (var batch in batches)
        {
            var progress = await client.GetProgressAsync(batch.ProviderBatchId, ct);
            reports.Add(progress.Ended
                ? await ApplyAsync(batch, progress, ct)
                : new EnrichmentCollectReport(batch.ProviderBatchId, progress, false, 0, 0, new Dictionary<BatchItemOutcome, int>(), 0, 0, 0));
        }

        return reports;
    }

    private async Task<EnrichmentCollectReport> ApplyAsync(ContentBatch batch, BatchProgress progress, CancellationToken ct)
    {
        var questions = await db.Questions
            .Include(q => q.Options)
            .Where(q => batch.QuestionIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, ct);

        var now = time.GetUtcNow();
        var tally = new Tally();
        await foreach (var result in client.GetResultsAsync(batch.ProviderBatchId, ct))
        {
            Apply(result, questions, batch.Model, now, tally);
        }

        batch.Status = ContentBatchStatus.Collected;
        batch.CollectedAt = now;
        batch.Succeeded = tally.Enriched;
        batch.Failed = tally.Failed;
        batch.InputTokens = tally.InputTokens;
        batch.OutputTokens = tally.OutputTokens;
        await db.SaveChangesAsync(ct);
        return tally.Report(batch.ProviderBatchId, progress);
    }

    /// <summary>Applies one answer to its question: the explanation if there was none, Claude's notes, and "in review".</summary>
    private void Apply(BatchItemResult result, Dictionary<int, Question> questions, string model, DateTimeOffset now, Tally tally)
    {
        tally.InputTokens += result.InputTokens;
        tally.OutputTokens += result.OutputTokens;
        if (!TryQuestionId(result.CustomId, out var id) || !questions.TryGetValue(id, out var question))
        {
            return;
        }

        if (result.Outcome != BatchItemOutcome.Succeeded)
        {
            tally.Failures[result.Outcome] = tally.Failures.GetValueOrDefault(result.Outcome) + 1;
            LogItemFailed(logger, id, result.Outcome, result.Detail);
            return;
        }

        // The curator may have edited or decided on the question while the batch ran: leave those alone.
        if (question.Status is not (QuestionStatus.Draft or QuestionStatus.InReview) || question.AiReview is not null)
        {
            return;
        }

        var parsed = EnrichmentPrompt.Parse(result.Text ?? string.Empty, question, model, now);
        if (parsed.Review is null)
        {
            tally.Rejected++;
            LogItemRejected(logger, id, parsed.Error);
            return;
        }

        if (question.Explanation.Length == 0)
        {
            question.Explanation = parsed.Explanation!;
            parsed.Review.ExplanationDrafted = true;
        }

        // A question without a topic takes Claude's choice; the reviewer sees that it was assigned (ADR 0003).
        if (question.TopicId is null && parsed.Review.SuggestedTopicId is { } topicId)
        {
            question.TopicId = topicId;
            parsed.Review.SuggestedTopicId = null;
            parsed.Review.TopicAssigned = true;
        }

        question.AiReview = parsed.Review;
        question.Status = QuestionStatus.InReview;
        question.UpdatedAt = now;
        tally.Enriched++;
        if (parsed.Review.Verdict != AnswerVerdict.Agrees)
        {
            tally.Disagreements++;
        }
    }

    /// <summary>Selects the questions, builds the requests and the estimate, and asks; the report says why when nothing goes.</summary>
    private async Task<(Plan? Plan, EnrichmentSubmitReport? Early)> PrepareAsync(
        EnrichmentSubmitOptions options,
        TokenPrices prices,
        Func<EnrichmentEstimate, Task<bool>>? confirm,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.Limit, EnrichmentSubmitOptions.MaxLimit);
        var questions = await SelectAsync(options, ct);
        if (questions.Count == 0)
        {
            return (null, new EnrichmentSubmitReport(0, null, null, null, false));
        }

        var requests = questions.Select(q => new EnrichmentRequest(CustomIdPrefix + q.Id.ToString(CultureInfo.InvariantCulture), EnrichmentPrompt.UserMessage(q))).ToList();
        var settings = new EnrichmentSettings(options.Model, options.Effort, options.MaxTokens);
        var estimate = EnrichmentCost.Estimate(requests, settings.MaxTokens, prices);
        if (options.DryRun)
        {
            return (null, new EnrichmentSubmitReport(questions.Count, null, requests[0].UserMessage, estimate, false));
        }

        if (confirm is not null && !await confirm(estimate))
        {
            return (null, new EnrichmentSubmitReport(questions.Count, null, null, estimate, true));
        }

        return (new Plan(questions, requests, settings, estimate), null);
    }

    /// <summary>
    /// Open questions without an explanation and not already in a batch, spread evenly over topic and difficulty, so a
    /// batch moves every topic toward a full easy/medium/hard set for the dailies instead of draining one topic first.
    /// </summary>
    private async Task<List<Question>> SelectAsync(EnrichmentSubmitOptions options, CancellationToken ct)
    {
        var slugs = options.Topics ?? [];
        if (slugs.FirstOrDefault(s => !EnrichmentSubmitOptions.IsKnownTopic(s)) is { } unknown)
        {
            throw new ArgumentException($"Unknown topic '{unknown}'.", nameof(options));
        }

        var anyTopic = slugs.Count == 0;
        var withoutTopic = anyTopic || slugs.Contains(EnrichmentSubmitOptions.UnassignedTopic);
        var topicIds = TopicCatalog.LaunchTopics.Where(t => slugs.Contains(t.Slug)).Select(t => t.Id).ToList();

        var pending = await PendingQuestionIdsAsync(ct);
        var candidates = await db.Questions
            .AsNoTracking()
            .Where(q => (q.Status == QuestionStatus.Draft || q.Status == QuestionStatus.InReview)
                && q.Explanation == string.Empty
                && q.AiReview == null
                && !pending.Contains(q.Id)
                && (q.TopicId == null ? withoutTopic : anyTopic || topicIds.Contains(q.TopicId.Value)))
            .Select(q => new { q.Id, q.TopicId, q.Difficulty })
            .ToListAsync(ct);

        // Round-robin over (topic, difficulty) groups, oldest first within each group.
        var groups = candidates
            .GroupBy(c => (c.TopicId, c.Difficulty))
            .OrderBy(g => g.Key.TopicId ?? int.MaxValue)
            .ThenBy(g => g.Key.Difficulty)
            .Select(g => g.OrderBy(c => c.Id).Select(c => c.Id).ToList())
            .ToList();
        var limit = Math.Min(options.Limit, EnrichmentSubmitOptions.MaxLimit);
        var ids = new List<int>(limit);
        for (var round = 0; ids.Count < limit && groups.Any(g => g.Count > round); round++)
        {
            ids.AddRange(groups.Where(g => g.Count > round).Select(g => g[round]).Take(limit - ids.Count));
        }

        var questions = await db.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => ids.Contains(q.Id))
            .ToListAsync(ct);
        return [.. questions.OrderBy(q => ids.IndexOf(q.Id))];
    }

    private async Task<HashSet<int>> PendingQuestionIdsAsync(CancellationToken ct)
    {
        var pending = await db.ContentBatches
            .Where(b => b.Kind == ContentBatchKind.Enrichment && b.Status == ContentBatchStatus.Submitted)
            .Select(b => b.QuestionIds)
            .ToListAsync(ct);
        return [.. pending.SelectMany(ids => ids)];
    }

    private static bool TryQuestionId(string customId, out int id)
    {
        id = 0;
        return customId.StartsWith(CustomIdPrefix, StringComparison.Ordinal)
            && int.TryParse(customId.AsSpan(CustomIdPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Submitted enrichment batch {BatchId} with {Count} questions")]
    private static partial void LogSubmitted(ILogger logger, string batchId, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Instant enrichment run {RunId}: enriched {Enriched} of {Count} questions")]
    private static partial void LogRanNow(ILogger logger, string runId, int enriched, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Question {QuestionId} was not enriched: {Outcome} {Detail}")]
    private static partial void LogItemFailed(ILogger logger, int questionId, BatchItemOutcome outcome, string? detail);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Question {QuestionId}: Claude's answer was rejected: {Reason}")]
    private static partial void LogItemRejected(ILogger logger, int questionId, string? reason);

    private sealed record Plan(List<Question> Questions, List<EnrichmentRequest> Requests, EnrichmentSettings Settings, EnrichmentEstimate Estimate);

    /// <summary>Running counts while answers are applied.</summary>
    private sealed class Tally
    {
        public int Enriched { get; set; }

        public int Disagreements { get; set; }

        public int Rejected { get; set; }

        public long InputTokens { get; set; }

        public long OutputTokens { get; set; }

        public Dictionary<BatchItemOutcome, int> Failures { get; } = [];

        public int Failed => Failures.Values.Sum() + Rejected;

        public EnrichmentCollectReport Report(string batchId, BatchProgress progress) =>
            new(batchId, progress, true, Enriched, Disagreements, Failures, Rejected, InputTokens, OutputTokens);
    }
}
