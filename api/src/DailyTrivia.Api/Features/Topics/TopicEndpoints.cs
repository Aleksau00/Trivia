using DailyTrivia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DailyTrivia.Api.Features.Topics;

public sealed record TopicDto(int Id, string Slug, string Name, string AccentColor);

public static class TopicEndpoints
{
    public static IEndpointRouteBuilder MapTopicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/topics").WithTags("Topics");

        group.MapGet("/", GetTopics)
            .WithName("GetTopics")
            .WithSummary("Lists the active topics a player can pick as interests.");

        return app;
    }

    private static async Task<Ok<List<TopicDto>>> GetTopics(AppDbContext db, CancellationToken ct)
    {
        var topics = await db.Topics
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .Select(t => new TopicDto(t.Id, t.Slug, t.Name, t.AccentColor))
            .ToListAsync(ct);

        return TypedResults.Ok(topics);
    }
}
