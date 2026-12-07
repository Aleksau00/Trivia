using DailyTrivia.Infrastructure.ContentPipeline;

namespace DailyTrivia.Api.Tests.Domain;

/// <summary>The cost shown before a batch is sent: the maximum must really be the most it can cost.</summary>
public class EnrichmentCostTests
{
    private static readonly EnrichmentRequest[] Requests =
    [
        new("q-1", "Question: Which river flows through Belgrade?"),
        new("q-2", "Question: Which river flows through Vienna?"),
    ];

    [Fact]
    public void The_maximum_assumes_every_question_uses_its_whole_cap()
    {
        var estimate = EnrichmentCost.Estimate(Requests, maxTokens: 4_000, new TokenPrices(InputPerMillion: 2m, OutputPerMillion: 10m));

        Assert.Equal(2, estimate.Questions);
        Assert.Equal(8_000, estimate.MaxOutputTokens);
        Assert.Equal(3_000, estimate.TypicalOutputTokens);
        Assert.Equal(((estimate.InputTokens * 2m) + (8_000 * 10m)) / 1_000_000m, estimate.MaxCost);
        Assert.True(estimate.TypicalCost < estimate.MaxCost);
    }

    [Fact]
    public void Input_is_counted_on_the_high_side()
    {
        var estimate = EnrichmentCost.Estimate(Requests, 4_000, new TokenPrices());

        // At about 4 characters a token the real count is lower than this estimate.
        var characters = Requests.Sum(r => EnrichmentPrompt.System.Length + r.UserMessage.Length);
        Assert.True(estimate.InputTokens > characters / 4);
    }

    [Fact]
    public void A_small_cap_lowers_the_typical_estimate_too()
    {
        var estimate = EnrichmentCost.Estimate(Requests, maxTokens: 1_000, new TokenPrices());

        Assert.Equal(2_000, estimate.TypicalOutputTokens);
        Assert.Equal(estimate.MaxOutputTokens, estimate.TypicalOutputTokens);
    }
}
