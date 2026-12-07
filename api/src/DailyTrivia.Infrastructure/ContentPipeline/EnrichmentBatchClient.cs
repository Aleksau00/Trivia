using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Anthropic.Models.Messages.Batches;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>Which model runs a batch, how hard it thinks (PRD §11.4: set effort explicitly per step) and the most it may write.</summary>
/// <param name="MaxTokens">Output cap per question, thinking included. It bounds the worst-case cost; an answer that hits it is retried next batch.</param>
public sealed record EnrichmentSettings(string Model, string Effort, int MaxTokens = EnrichmentSettings.DefaultMaxTokens)
{
    public const string DefaultModel = "claude-opus-5-5";

    /// <summary>
    /// Instant mode (--now) skips the batch queue and pays the standard price, so it uses Claude Sonnet 5.5, whose standard
    /// price equals Claude Opus 5.5's batch price (ADR 0002).
    /// </summary>
    public const string InstantModel = "claude-sonnet-5-5";
    public const string DefaultEffort = "medium";

    /// <summary>A normal answer uses 500-1,500 tokens; 4,000 leaves room for thinking without letting one question run away.</summary>
    public const int DefaultMaxTokens = 4_000;
    public const int MinMaxTokens = 1_000;
    public const int MaxMaxTokens = 16_000;

    public static readonly string[] Efforts = ["low", "medium", "high"];
}

public sealed record EnrichmentRequest(string CustomId, string UserMessage);

public enum BatchItemOutcome
{
    Succeeded,

    /// <summary>Claude declined (stop_reason "refusal"); the output may not match the schema.</summary>
    Refused,

    /// <summary>Hit max_tokens; the JSON is incomplete.</summary>
    Truncated,
    Errored,
    Expired,
    Canceled,
}

public sealed record BatchItemResult(string CustomId, BatchItemOutcome Outcome, string? Text, long InputTokens, long OutputTokens, string? Detail);

public sealed record BatchProgress(bool Ended, long Processing, long Succeeded, long Errored, long Expired, long Canceled);

/// <summary>The Claude API calls the enrichment step needs, behind an interface so tests can fake them.</summary>
public interface IEnrichmentBatchClient
{
    /// <summary>Sends one question straight away (instant mode). API errors come back as an errored result, not an exception.</summary>
    Task<BatchItemResult> SendAsync(EnrichmentRequest request, EnrichmentSettings settings, CancellationToken ct);

    Task<string> SubmitAsync(IReadOnlyList<EnrichmentRequest> requests, EnrichmentSettings settings, CancellationToken ct);

    Task<BatchProgress> GetProgressAsync(string batchId, CancellationToken ct);

    IAsyncEnumerable<BatchItemResult> GetResultsAsync(string batchId, CancellationToken ct);
}

/// <summary>The Claude API through the official C# SDK. Batches cost half the standard price (PRD §11.4).</summary>
public sealed class AnthropicEnrichmentBatchClient(AnthropicClient client) : IEnrichmentBatchClient
{
    public async Task<BatchItemResult> SendAsync(EnrichmentRequest request, EnrichmentSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            var message = await client.Messages.Create(
                new MessageCreateParams
                {
                    Model = settings.Model,
                    MaxTokens = settings.MaxTokens,
                    System = EnrichmentPrompt.System,
                    Thinking = new ThinkingConfigAdaptive(),
                    OutputConfig = OutputConfigFor(settings),
                    Messages = [new UserMessageParam { Content = request.UserMessage }],
                },
                ct);
            return ToResult(request.CustomId, message);
        }
        catch (AnthropicException ex)
        {
            return new BatchItemResult(request.CustomId, BatchItemOutcome.Errored, null, 0, 0, ex.Message);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            return new BatchItemResult(request.CustomId, BatchItemOutcome.Errored, null, 0, 0, $"Timed out: {ex.Message}");
        }
    }

    public async Task<string> SubmitAsync(IReadOnlyList<EnrichmentRequest> requests, EnrichmentSettings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(settings);

        var batch = await client.Messages.Batches.Create(
            new BatchCreateParams
            {
                Requests =
                [
                    .. requests.Select(r => new Request
                    {
                        CustomID = r.CustomId,
                        Params = new Params
                        {
                            Model = settings.Model,
                            MaxTokens = settings.MaxTokens,
                            System = EnrichmentPrompt.System,
                            Thinking = new ThinkingConfigAdaptive(),
                            OutputConfig = OutputConfigFor(settings),
                            Messages = [new UserMessageParam { Content = r.UserMessage }],
                        },
                    }),
                ],
            },
            ct);
        return batch.ID;
    }

    public async Task<BatchProgress> GetProgressAsync(string batchId, CancellationToken ct)
    {
        var batch = await client.Messages.Batches.Retrieve(batchId, cancellationToken: ct);
        var counts = batch.RequestCounts;
        return new BatchProgress(
            batch.ProcessingStatus == ProcessingStatus.Ended,
            counts.Processing,
            counts.Succeeded,
            counts.Errored,
            counts.Expired,
            counts.Canceled);
    }

    public async IAsyncEnumerable<BatchItemResult> GetResultsAsync(string batchId, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var item in client.Messages.Batches.ResultsStreaming(batchId, cancellationToken: ct).WithCancellation(ct))
        {
            if (item.Result.TryPickSucceeded(out var succeeded))
            {
                yield return ToResult(item.CustomID, succeeded.Message);
            }
            else if (item.Result.TryPickErrored(out var errored))
            {
                yield return new BatchItemResult(item.CustomID, BatchItemOutcome.Errored, null, 0, 0, errored.Error.ToString());
            }
            else if (item.Result.TryPickExpired(out _))
            {
                yield return new BatchItemResult(item.CustomID, BatchItemOutcome.Expired, null, 0, 0, null);
            }
            else
            {
                yield return new BatchItemResult(item.CustomID, BatchItemOutcome.Canceled, null, 0, 0, null);
            }
        }
    }

    private static OutputConfig OutputConfigFor(EnrichmentSettings settings) => new()
    {
        Effort = settings.Effort switch
        {
            "low" => Effort.Low,
            "high" => Effort.High,
            _ => Effort.Medium,
        },
        Format = new JsonOutputFormat { Schema = EnrichmentPrompt.Schema.ToDictionary() },
    };

    private static BatchItemResult ToResult(string customId, Message message)
    {
        var text = string.Concat(message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        var outcome = message.StopReason == StopReason.Refusal ? BatchItemOutcome.Refused
            : message.StopReason == StopReason.MaxTokens ? BatchItemOutcome.Truncated
            : BatchItemOutcome.Succeeded;
        return new BatchItemResult(customId, outcome, text, message.Usage.InputTokens, message.Usage.OutputTokens, message.StopReason?.ToString());
    }
}
