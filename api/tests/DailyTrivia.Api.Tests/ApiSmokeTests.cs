using System.Net;
using System.Net.Http.Json;
using DailyTrivia.Api.Features.Topics;
using DailyTrivia.Api.Tests.Infrastructure;

namespace DailyTrivia.Api.Tests;

public class ApiSmokeTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Topics_endpoint_returns_the_eight_seeded_topics_in_order()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        var topics = await client.GetFromJsonAsync<List<TopicDto>>("/api/topics", TestContext.Current.CancellationToken);

        Assert.NotNull(topics);
        Assert.Equal(8, topics.Count);
        Assert.Equal("science", topics[0].Slug);
        Assert.Equal("technology", topics[^1].Slug);
    }

    [Fact]
    public async Task OpenApi_document_is_served_in_development()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
