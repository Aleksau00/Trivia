using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using DailyTrivia.Api.Features.Admin;
using DailyTrivia.Api.Tests.Domain;
using DailyTrivia.Api.Tests.Infrastructure;
using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.ContentPipeline;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DailyTrivia.Api.Tests;

/// <summary>AI enrichment against a real database, with the Message Batches API faked (PRD §11.4 step 2).</summary>
public class QuestionEnricherTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Submits_questions_without_explanations_and_applies_the_results()
    {
        factory.SkipIfUnavailable();
        var good = await AddQuestionAsync("Which river flows through Belgrade?", QuestionStatus.Draft);
        var refused = await AddQuestionAsync("Which river flows through Vienna?", QuestionStatus.Draft);
        var broken = await AddQuestionAsync("Which river flows through Budapest?", QuestionStatus.InReview);
        var explained = await AddQuestionAsync("Which river flows through Bratislava?", QuestionStatus.Draft, "Already written.");
        var archived = await AddQuestionAsync("Which river flows through Novi Sad?", QuestionStatus.Archived);
        var batches = new FakeBatches();

        // Submit: only open questions with no explanation go, and a question already in a batch isn't sent twice.
        var submitted = await EnricherAsync(batches, e => e.SubmitAsync(new EnrichmentSubmitOptions(Limit: 200), new TokenPrices(), null, Ct));
        var sent = batches.Submitted.Select(r => r.CustomId).ToList();
        Assert.Contains($"q-{good}", sent);
        Assert.Contains($"q-{broken}", sent);
        Assert.DoesNotContain($"q-{explained}", sent);
        Assert.DoesNotContain($"q-{archived}", sent);
        Assert.Equal(sent.Count, submitted.Selected);
        var sentBefore = batches.Submitted.Count;
        await EnricherAsync(batches, e => e.SubmitAsync(new EnrichmentSubmitOptions(Limit: 200), new TokenPrices(), null, Ct));
        Assert.DoesNotContain(batches.Submitted.Skip(sentBefore), r => sent.Contains(r.CustomId));

        // Collect before the batch ends changes nothing.
        var early = (await EnricherAsync(batches, e => e.CollectAsync(Ct))).Single(r => r.BatchId == batches.Id);
        Assert.False(early.Collected);

        batches.Ended = true;
        batches.Results =
        [
            new($"q-{good}", BatchItemOutcome.Succeeded, EnrichmentPromptTests.Answer(answerCheck: "disagrees"), 900, 300, null),
            new($"q-{refused}", BatchItemOutcome.Refused, string.Empty, 900, 10, "refusal"),
            new($"q-{broken}", BatchItemOutcome.Succeeded, "{\"explanation\":", 900, 5, null),
        ];
        var report = (await EnricherAsync(batches, e => e.CollectAsync(Ct))).Single(r => r.BatchId == batches.Id);

        Assert.True(report.Collected);
        Assert.Equal(1, report.Enriched);
        Assert.Equal(1, report.Disagreements);
        Assert.Equal(1, report.Failures[BatchItemOutcome.Refused]);
        Assert.Equal(1, report.Rejected);
        Assert.Equal(2700, report.InputTokens);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var enriched = await db.Questions.AsNoTracking().SingleAsync(q => q.Id == good, Ct);
            Assert.Equal(QuestionStatus.InReview, enriched.Status);
            Assert.StartsWith("The Danube flows", enriched.Explanation, StringComparison.Ordinal);
            Assert.True(enriched.AiReview!.ExplanationDrafted);
            Assert.Equal(AnswerVerdict.Disagrees, enriched.AiReview.Verdict);

            // Failed items are untouched, so the next batch picks them up again.
            var untouched = await db.Questions.AsNoTracking().Where(q => q.Id == refused || q.Id == broken).ToListAsync(Ct);
            Assert.All(untouched, q => Assert.Null(q.AiReview));
            Assert.All(untouched, q => Assert.Equal(string.Empty, q.Explanation));
            Assert.Equal(QuestionStatus.Draft, untouched.Single(q => q.Id == refused).Status);

            var batch = await db.ContentBatches.AsNoTracking().SingleAsync(b => b.ProviderBatchId == batches.Id, Ct);
            Assert.Equal(ContentBatchStatus.Collected, batch.Status);
            Assert.Equal(2, batch.Failed);
        }

        batches.Submitted.Clear();
        await EnricherAsync(batches, e => e.SubmitAsync(new EnrichmentSubmitOptions(Limit: 200), new TokenPrices(), null, Ct));
        Assert.Contains($"q-{refused}", batches.Submitted.Select(r => r.CustomId));
        Assert.DoesNotContain($"q-{good}", batches.Submitted.Select(r => r.CustomId));

        // The reviewer sees Claude's notes in the admin app.
        using var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.AdminTokenAsync());
        var dto = await admin.GetFromJsonAsync<AdminQuestionDto>($"/api/admin/questions/{good}", TestPlayer.Json, Ct);
        Assert.Equal(AnswerVerdict.Disagrees, dto!.AiReview!.Verdict);
        Assert.True(dto.AiReview.ExplanationDrafted);
    }

    [Fact]
    public async Task A_dry_run_sends_nothing()
    {
        factory.SkipIfUnavailable();
        await AddQuestionAsync("Which river flows through Passau?", QuestionStatus.Draft);
        var batches = new FakeBatches();

        var report = await EnricherAsync(batches, e => e.SubmitAsync(new EnrichmentSubmitOptions(DryRun: true), new TokenPrices(), null, Ct));

        Assert.True(report.Selected > 0);
        Assert.Contains("[marked correct]", report.SamplePrompt, StringComparison.Ordinal);
        Assert.Empty(batches.Submitted);
    }

    [Fact]
    public async Task Saying_no_at_the_cost_prompt_sends_nothing()
    {
        factory.SkipIfUnavailable();
        await AddQuestionAsync("Which river flows through Linz?", QuestionStatus.Draft);
        var batches = new FakeBatches();
        var batchesBefore = await CountBatchesAsync();
        EnrichmentEstimate? shown = null;

        var report = await EnricherAsync(batches, e => e.SubmitAsync(
            new EnrichmentSubmitOptions(Limit: 3, MaxTokens: 2_000),
            new TokenPrices(),
            estimate =>
            {
                shown = estimate;
                return Task.FromResult(false);
            },
            Ct));

        Assert.True(report.Declined);
        Assert.Empty(batches.Submitted);
        Assert.Equal(report.Selected * 2_000L, shown!.MaxOutputTokens);
        Assert.Null(report.BatchId);
        Assert.Equal(batchesBefore, await CountBatchesAsync());
    }

    [Fact]
    public async Task One_run_cannot_send_more_than_the_cap()
    {
        factory.SkipIfUnavailable();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => EnricherAsync(new FakeBatches(), e => e.SubmitAsync(
            new EnrichmentSubmitOptions(Limit: EnrichmentSubmitOptions.MaxLimit + 1), new TokenPrices(), null, Ct)));
    }

    [Fact]
    public async Task A_question_without_a_topic_takes_the_topic_Claude_chooses()
    {
        factory.SkipIfUnavailable();
        var id = await AddQuestionAsync("Which river flows through Belgrade, the capital?", QuestionStatus.Draft, topicId: null);
        var batches = new FakeBatches();

        await EnricherAsync(batches, e => e.SubmitAsync(
            new EnrichmentSubmitOptions(Topics: [EnrichmentSubmitOptions.UnassignedTopic]), new TokenPrices(), null, Ct));
        var sent = Assert.Single(batches.Submitted);
        Assert.Contains("Topic: none yet", sent.UserMessage, StringComparison.Ordinal);

        batches.Ended = true;
        batches.Results = [new($"q-{id}", BatchItemOutcome.Succeeded, EnrichmentPromptTests.Answer(betterTopic: "geography"), 900, 300, null)];
        await EnricherAsync(batches, e => e.CollectAsync(Ct));

        await using var scope = factory.Services.CreateAsyncScope();
        var question = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Questions.AsNoTracking().SingleAsync(q => q.Id == id, Ct);
        Assert.Equal(3, question.TopicId);
        Assert.True(question.AiReview!.TopicAssigned);
        Assert.Null(question.AiReview.SuggestedTopicId);
    }

    [Fact]
    public async Task A_batch_is_spread_over_topics_and_difficulties()
    {
        factory.SkipIfUnavailable();
        var easy1 = await AddQuestionAsync("Who won the 1998 football World Cup?", QuestionStatus.Draft, topicId: 6, difficulty: Difficulty.Easy);
        await AddQuestionAsync("Who won the 2002 football World Cup?", QuestionStatus.Draft, topicId: 6, difficulty: Difficulty.Easy);
        var hard = await AddQuestionAsync("Who won the 1934 football World Cup?", QuestionStatus.Draft, topicId: 6, difficulty: Difficulty.Hard);
        var tech = await AddQuestionAsync("Which company made the first iPhone?", QuestionStatus.Draft, topicId: 8, difficulty: Difficulty.Medium);
        await AddQuestionAsync("Which river is the longest in Europe?", QuestionStatus.Draft, topicId: 3);
        var batches = new FakeBatches();

        await EnricherAsync(batches, e => e.SubmitAsync(
            new EnrichmentSubmitOptions(Limit: 3, Topics: ["sports", "technology"]), new TokenPrices(), null, Ct));

        // One from each (topic, difficulty) group before a second from any; other topics are left out.
        Assert.Equal([$"q-{easy1}", $"q-{hard}", $"q-{tech}"], batches.Submitted.Select(r => r.CustomId));
    }

    [Fact]
    public async Task An_unknown_topic_is_refused()
    {
        factory.SkipIfUnavailable();

        await Assert.ThrowsAsync<ArgumentException>(() => EnricherAsync(new FakeBatches(), e => e.SubmitAsync(
            new EnrichmentSubmitOptions(Topics: ["politics"]), new TokenPrices(), null, Ct)));
    }

    private async Task<int> CountBatchesAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ContentBatches.CountAsync(Ct);
    }

    [Fact]
    public async Task Instant_mode_applies_each_answer_and_keeps_failures_for_the_next_run()
    {
        factory.SkipIfUnavailable();
        var good = await AddQuestionAsync("Who directed the film Jaws?", QuestionStatus.Draft, topicId: 5);
        var refused = await AddQuestionAsync("Who directed the film Alien?", QuestionStatus.Draft, topicId: 5);
        var batches = new FakeBatches();
        batches.Direct[$"q-{good}"] = new($"q-{good}", BatchItemOutcome.Succeeded, EnrichmentPromptTests.Answer(), 900, 300, null);
        batches.Direct[$"q-{refused}"] = new($"q-{refused}", BatchItemOutcome.Refused, string.Empty, 900, 10, "refusal");
        var answered = new List<int>();
        var options = new EnrichmentSubmitOptions(Model: EnrichmentSettings.InstantModel, Topics: ["entertainment"]);

        var report = await EnricherAsync(batches, e => e.RunNowAsync(options, new TokenPrices(), null, new SyncProgress(answered), Ct));

        Assert.Equal(2, report.Selected);
        Assert.All(batches.Sent, s => Assert.Equal(EnrichmentSettings.InstantModel, s.Model));
        Assert.Equal([1, 2], answered);
        var result = Assert.IsType<EnrichmentCollectReport>(report.Result);
        Assert.Equal(1, result.Enriched);
        Assert.Equal(1, result.Failures[BatchItemOutcome.Refused]);
        Assert.Equal(1800, result.InputTokens);
        Assert.Empty(batches.Submitted); // no batch queue

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var enriched = await db.Questions.AsNoTracking().SingleAsync(q => q.Id == good, Ct);
            Assert.Equal(QuestionStatus.InReview, enriched.Status);
            Assert.True(enriched.AiReview!.ExplanationDrafted);
            var untouched = await db.Questions.AsNoTracking().SingleAsync(q => q.Id == refused, Ct);
            Assert.Null(untouched.AiReview);
            Assert.Equal(QuestionStatus.Draft, untouched.Status);

            var run = await db.ContentBatches.AsNoTracking().SingleAsync(b => b.ProviderBatchId == report.BatchId, Ct);
            Assert.Equal(ContentBatchStatus.Collected, run.Status);
            Assert.Equal(EnrichmentSettings.InstantModel, run.Model);
            Assert.Equal((1, 1, 1800L), (run.Succeeded, run.Failed, run.InputTokens));
            Assert.NotNull(run.CollectedAt);
        }

        // Nothing waits for 'collect', and the refused question goes again next time.
        Assert.DoesNotContain(await EnricherAsync(batches, e => e.CollectAsync(Ct)), r => r.BatchId == report.BatchId);
        var again = await EnricherAsync(batches, e => e.RunNowAsync(options with { DryRun = true }, new TokenPrices(), null, null, Ct));
        Assert.Equal(1, again.Selected);
    }

    [Fact]
    public async Task Instant_mode_stops_when_the_first_requests_all_fail()
    {
        factory.SkipIfUnavailable();
        for (var i = 1; i <= 10; i++)
        {
            await AddQuestionAsync($"What is the chemical symbol of element number {i}?", QuestionStatus.Draft, topicId: 1);
        }

        // No answers configured: every request errors, as with no credit or a bad key.
        var batches = new FakeBatches { SendDelay = TimeSpan.FromMilliseconds(100) };
        var report = await EnricherAsync(batches, e => e.RunNowAsync(
            new EnrichmentSubmitOptions(Topics: ["science"]), new TokenPrices(), null, null, Ct));

        var result = report.Result!;
        Assert.Equal(0, result.Enriched);
        Assert.InRange(result.Failures[BatchItemOutcome.Errored], 3, 9);
        Assert.True(result.Progress.Canceled > 0);
    }

    private async Task<T> EnricherAsync<T>(FakeBatches batches, Func<QuestionEnricher, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var enricher = new QuestionEnricher(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(), batches, TimeProvider.System, NullLogger<QuestionEnricher>.Instance);
        return await action(enricher);
    }

    private async Task<int> AddQuestionAsync(
        string prompt, QuestionStatus status, string explanation = "", int? topicId = 3, Difficulty difficulty = Difficulty.Medium)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var question = new Question
        {
            TopicId = topicId,
            Type = QuestionType.MultipleChoice,
            Difficulty = difficulty,
            Prompt = prompt,
            Explanation = explanation,
            Origin = ContentOrigin.OpenTdb,
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            Options =
            [
                new() { Text = "Danube", IsCorrect = true, SortOrder = 0 },
                new() { Text = "Rhine", SortOrder = 1 },
                new() { Text = "Seine", SortOrder = 2 },
                new() { Text = "Volga", SortOrder = 3 },
            ],
        };
        db.Questions.Add(question);
        await db.SaveChangesAsync(Ct);
        return question.Id;
    }

    /// <summary>Records progress reports as they happen (Progress&lt;T&gt; would post them later).</summary>
    private sealed class SyncProgress(List<int> values) : IProgress<int>
    {
        public void Report(int value) => values.Add(value);
    }

    private sealed class FakeBatches : IEnrichmentBatchClient
    {
        public string Id { get; } = $"msgbatch_{Guid.NewGuid():N}";

        public List<EnrichmentRequest> Submitted { get; } = [];

        public bool Ended { get; set; }

        public IReadOnlyList<BatchItemResult> Results { get; set; } = [];

        /// <summary>Answers for instant mode, by custom id; any other question errors.</summary>
        public Dictionary<string, BatchItemResult> Direct { get; } = [];

        public TimeSpan SendDelay { get; set; }

        public System.Collections.Concurrent.ConcurrentBag<(string CustomId, string Model)> Sent { get; } = [];

        private int _submissions;

        public async Task<BatchItemResult> SendAsync(EnrichmentRequest request, EnrichmentSettings settings, CancellationToken ct)
        {
            Sent.Add((request.CustomId, settings.Model));
            await Task.Delay(SendDelay, ct);
            return Direct.GetValueOrDefault(request.CustomId)
                ?? new BatchItemResult(request.CustomId, BatchItemOutcome.Errored, null, 0, 0, "credit balance is too low");
        }

        public Task<string> SubmitAsync(IReadOnlyList<EnrichmentRequest> requests, EnrichmentSettings settings, CancellationToken ct)
        {
            Submitted.AddRange(requests);
            // The first batch keeps the id the test collects; later ones get their own.
            return Task.FromResult(_submissions++ == 0 ? Id : $"{Id}_{_submissions}");
        }

        public Task<BatchProgress> GetProgressAsync(string batchId, CancellationToken ct) =>
            Task.FromResult(batchId == Id && Ended
                ? new BatchProgress(true, 0, Results.Count, 0, 0, 0)
                : new BatchProgress(false, Submitted.Count, 0, 0, 0, 0));

        public async IAsyncEnumerable<BatchItemResult> GetResultsAsync(string batchId, [EnumeratorCancellation] CancellationToken ct)
        {
            foreach (var result in Results)
            {
                await Task.Yield();
                yield return result;
            }
        }
    }
}
