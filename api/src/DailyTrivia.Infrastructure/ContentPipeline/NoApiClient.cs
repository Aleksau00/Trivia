using System.Runtime.CompilerServices;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>
/// Stands in for the Claude API in the commands that draft in Claude Code, so they can never spend money (ADR 0004).
/// </summary>
public sealed class NoApiClient : IEnrichmentBatchClient
{
    private const string Message = "This command doesn't use the Claude API.";

    public Task<BatchItemResult> SendAsync(EnrichmentRequest request, EnrichmentSettings settings, CancellationToken ct) =>
        throw new InvalidOperationException(Message);

    public Task<string> SubmitAsync(IReadOnlyList<EnrichmentRequest> requests, EnrichmentSettings settings, CancellationToken ct) =>
        throw new InvalidOperationException(Message);

    public Task<BatchProgress> GetProgressAsync(string batchId, CancellationToken ct) =>
        throw new InvalidOperationException(Message);

    public async IAsyncEnumerable<BatchItemResult> GetResultsAsync(string batchId, [EnumeratorCancellation] CancellationToken ct)
    {
        await Task.CompletedTask;
        throw new InvalidOperationException(Message);
#pragma warning disable CS0162 // Unreachable, but an iterator needs a yield.
        yield break;
#pragma warning restore CS0162
    }
}
