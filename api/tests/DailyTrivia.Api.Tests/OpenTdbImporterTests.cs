using System.Net;
using System.Text;
using System.Text.Json;
using DailyTrivia.Api.Tests.Infrastructure;
using DailyTrivia.Domain.Content;
using DailyTrivia.Infrastructure.ContentPipeline;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DailyTrivia.Api.Tests;

/// <summary>The Open Trivia DB import against a real database, with the remote API faked (PRD §11.4 step 1).</summary>
public class OpenTdbImporterTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Imports_drafts_and_skips_exact_and_near_duplicates()
    {
        factory.SkipIfUnavailable();
        var api = new FakeOpenTdb(
        [
            Q("multiple", "medium", "Geography", "Which river flows through the city of Belgrade?", "Danube", "Rhine", "Seine", "Volga"),
            Q("boolean", "easy", "Geography", "Mount Everest is in Nepal & China.", "True", "False"),
            Q("multiple", "hard", "Geography", "Which river flows through the city of Belgrade ?", "Sava", "Rhine", "Seine", "Volga"),
            Q("multiple", "easy", "Geography", "Which of these is a continent?", "Asia", "All of the above", "Rome", "Nile"),
        ]);

        var first = await ImportAsync(api);

        Assert.Equal(2, first.Imported);
        Assert.Equal(1, first.Duplicates); // the near-identical Belgrade question
        Assert.Equal(1, first.Invalid); // "All of the above"
        Assert.Equal(["General Knowledge"], first.UnmappedCategories);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var imported = await db.Questions.Include(q => q.Options)
                .Where(q => q.Origin == ContentOrigin.OpenTdb)
                .ToListAsync(Ct);
            Assert.Equal(2, imported.Count);
            Assert.All(imported, q =>
            {
                Assert.Equal(QuestionStatus.Draft, q.Status);
                Assert.Equal(OpenTdbMapping.Attribution, q.Attribution);
                Assert.Equal(3, q.TopicId);
            });
            Assert.Contains(imported, q => q.Prompt == "Mount Everest is in Nepal & China.");
        }

        // Running it again imports nothing new.
        var second = await ImportAsync(new FakeOpenTdb(api.Questions));
        Assert.Equal(0, second.Imported);
        Assert.Equal(3, second.Duplicates);
    }

    private async Task<OpenTdbImportReport> ImportAsync(FakeOpenTdb api)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        using var http = new HttpClient(api) { BaseAddress = OpenTdbClient.DefaultBaseAddress };
        var importer = new OpenTdbImporter(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            new OpenTdbClient(http, TimeSpan.Zero),
            TimeProvider.System,
            NullLogger<OpenTdbImporter>.Instance);
        return await importer.ImportAsync(new OpenTdbImportOptions(), Ct);
    }

    private static Dictionary<string, object> Q(string type, string difficulty, string category, string question, string correct, params string[] incorrect) =>
        new()
        {
            ["type"] = type,
            ["difficulty"] = difficulty,
            ["category"] = Uri.EscapeDataString(category),
            ["question"] = Uri.EscapeDataString(question),
            ["correct_answer"] = Uri.EscapeDataString(correct),
            ["incorrect_answers"] = incorrect.Select(Uri.EscapeDataString).ToArray(),
        };

    /// <summary>Serves one batch of Geography questions, then reports the token as used up.</summary>
    private sealed class FakeOpenTdb(IReadOnlyList<Dictionary<string, object>> questions) : HttpMessageHandler
    {
        private bool _served;

        public IReadOnlyList<Dictionary<string, object>> Questions => questions;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            object body = path switch
            {
                "/api_category.php" => new
                {
                    trivia_categories = new[] { new { id = 9, name = "General Knowledge" }, new { id = 22, name = "Geography" } },
                },
                "/api_token.php" => new { response_code = 0, token = "test-token" },
                "/api.php" when request.RequestUri.Query.Contains("category=22", StringComparison.Ordinal) && !_served
                    => new { response_code = 0, results = questions },
                _ => new { response_code = 4, results = Array.Empty<object>() },
            };
            if (path == "/api.php" && request.RequestUri.Query.Contains("category=22", StringComparison.Ordinal))
            {
                _served = true;
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            });
        }
    }
}
