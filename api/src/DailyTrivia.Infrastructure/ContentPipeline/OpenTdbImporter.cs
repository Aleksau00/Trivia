using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DailyTrivia.Infrastructure.ContentPipeline;

public sealed record OpenTdbImportOptions
{
    /// <summary>Most questions to take from each source category.</summary>
    public int MaxPerCategory { get; init; } = 50;

    /// <summary>pg_trgm similarity at or above which a prompt counts as a near-duplicate of one in the same topic.</summary>
    public double SimilarityThreshold { get; init; } = 0.8;

    /// <summary>Fetch and check everything, but save nothing.</summary>
    public bool DryRun { get; init; }

    /// <summary>Only these source categories (names as Open Trivia DB lists them, any case); all mapped ones when empty.</summary>
    public IReadOnlyList<string> Categories { get; init; } = [];
}

public sealed class OpenTdbImportReport
{
    public int Imported { get; set; }

    public int Duplicates { get; set; }

    public int Invalid { get; set; }

    public Dictionary<int, int> ImportedPerTopic { get; } = [];

    /// <summary>Imported without a topic (General Knowledge), waiting for Claude's topic check or the curator.</summary>
    public int ImportedUnassigned { get; set; }

    /// <summary>Requested categories that Open Trivia DB doesn't list.</summary>
    public List<string> UnknownCategories { get; } = [];

    public List<string> UnmappedCategories { get; } = [];
}

/// <summary>
/// Imports Open Trivia DB questions as drafts (PRD §11.4 step 1): decoded and normalized, mapped to topics,
/// de-duplicated exactly (source hash) and approximately (pg_trgm similarity), with license and attribution kept.
/// </summary>
public sealed partial class OpenTdbImporter(AppDbContext db, OpenTdbClient client, TimeProvider time, ILogger<OpenTdbImporter> logger)
{
    public async Task<OpenTdbImportReport> ImportAsync(OpenTdbImportOptions options, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        var report = new OpenTdbImportReport();
        var categories = await client.GetCategoriesAsync(ct);
        report.UnmappedCategories.AddRange(categories
            .Where(c => !OpenTdbMapping.TryMapCategory(c.Name, out _))
            .Select(c => c.Name));
        report.UnknownCategories.AddRange(options.Categories
            .Where(name => !categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))));

        var selected = categories.Where(c => OpenTdbMapping.TryMapCategory(c.Name, out _)
            && (options.Categories.Count == 0
                || options.Categories.Any(name => string.Equals(name, c.Name, StringComparison.OrdinalIgnoreCase))));
        var token = await client.RequestTokenAsync(ct);
        foreach (var category in selected)
        {
            var taken = 0;
            var batch = OpenTdbClient.MaxBatchSize;
            var rateLimited = 0;
            while (taken < options.MaxPerCategory)
            {
                var (code, questions) = await client.GetQuestionsAsync(
                    category.Id, Math.Min(batch, options.MaxPerCategory - taken), token, ct);
                if (code == OpenTdbResponseCode.RateLimit && ++rateLimited <= 3)
                {
                    continue; // The client already waits between calls; just ask again.
                }

                // Fewer questions left than asked for: ask for fewer. With a session token the API answers this with
                // "token empty" (code 4), not "no results" (code 1), even though some questions are left.
                if (code is OpenTdbResponseCode.NoResults or OpenTdbResponseCode.TokenEmpty && batch > 1)
                {
                    batch = Math.Max(1, batch / 2);
                    continue;
                }

                if (code != OpenTdbResponseCode.Success || questions.Count == 0)
                {
                    break; // Category exhausted for this token, or nothing left.
                }

                taken += questions.Count;
                foreach (var source in questions)
                {
                    await ImportOneAsync(source, options, report, ct);
                }
            }

            LogCategoryDone(category.Name, taken);
        }

        return report;
    }

    private async Task ImportOneAsync(OpenTdbQuestion source, OpenTdbImportOptions options, OpenTdbImportReport report, CancellationToken ct)
    {
        var (question, skipReason) = OpenTdbMapping.ToDraft(source, time.GetUtcNow());
        if (question is null)
        {
            report.Invalid++;
            LogSkipped(source.Question, skipReason ?? "invalid");
            return;
        }

        if (await IsDuplicateAsync(question, options.SimilarityThreshold, ct))
        {
            report.Duplicates++;
            return;
        }

        if (!options.DryRun)
        {
            db.Questions.Add(question);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }

        report.Imported++;
        if (question.TopicId is { } topicId)
        {
            report.ImportedPerTopic[topicId] = report.ImportedPerTopic.GetValueOrDefault(topicId) + 1;
        }
        else
        {
            report.ImportedUnassigned++;
        }
    }

    private async Task<bool> IsDuplicateAsync(Question question, double threshold, CancellationToken ct)
    {
        if (await db.Questions.AnyAsync(q => q.Origin == question.Origin && q.ExternalId == question.ExternalId, ct))
        {
            return true;
        }

        // Compare within the topic, plus the questions without one; a question without a topic is compared with all.
        var similar = question.TopicId is { } topicId
            ? db.Database.SqlQuery<int>($"""
                SELECT id AS "Value" FROM questions
                WHERE (topic_id = {topicId} OR topic_id IS NULL) AND similarity(prompt, {question.Prompt}) >= {threshold}
                """)
            : db.Database.SqlQuery<int>($"""
                SELECT id AS "Value" FROM questions
                WHERE similarity(prompt, {question.Prompt}) >= {threshold}
                """);
        return await similar.AnyAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Skipped '{Question}': {Reason}")]
    private partial void LogSkipped(string question, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Category}: fetched {Count} questions")]
    private partial void LogCategoryDone(string category, int count);
}
