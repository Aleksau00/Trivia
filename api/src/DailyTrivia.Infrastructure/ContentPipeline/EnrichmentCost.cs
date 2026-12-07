namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>
/// Prices in US dollars per million tokens. The defaults are the PRD's reference for Claude Opus 5.5 ($4 / $20), halved for
/// the Message Batches API (§11.4); they are also Claude Sonnet 5.5's standard price, which instant mode pays (ADR 0002).
/// Prices change: override them in the content tool's appsettings.json (Prices for batches, InstantPrices for --now).
/// </summary>
public sealed record TokenPrices(decimal InputPerMillion = 2m, decimal OutputPerMillion = 10m);

/// <param name="MaxCost">The most the batch can cost: every question using its whole output cap.</param>
public sealed record EnrichmentEstimate(
    int Questions,
    long InputTokens,
    long TypicalOutputTokens,
    long MaxOutputTokens,
    decimal TypicalCost,
    decimal MaxCost);

/// <summary>What a batch will cost before it is sent, so the curator can say no (a safeguard against surprises).</summary>
public static class EnrichmentCost
{
    /// <summary>An answer with medium-effort thinking usually takes 500-1,500 output tokens.</summary>
    public const int TypicalOutputTokens = 1_500;

    /// <summary>The JSON schema and request framing, added to every question's input.</summary>
    private const int OverheadTokens = 400;

    /// <summary>English runs about 4 characters a token; counting 3 keeps the estimate on the high side.</summary>
    private const double CharactersPerToken = 3;

    public static EnrichmentEstimate Estimate(IReadOnlyList<EnrichmentRequest> requests, int maxTokens, TokenPrices prices)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(prices);
        var input = requests.Sum(r => (long)Math.Ceiling((EnrichmentPrompt.System.Length + r.UserMessage.Length) / CharactersPerToken) + OverheadTokens);
        var typical = requests.Count * (long)Math.Min(TypicalOutputTokens, maxTokens);
        var max = requests.Count * (long)maxTokens;
        return new EnrichmentEstimate(requests.Count, input, typical, max, Cost(input, typical, prices), Cost(input, max, prices));
    }

    private static decimal Cost(long input, long output, TokenPrices prices) =>
        (input * prices.InputPerMillion + output * prices.OutputPerMillion) / 1_000_000m;
}
