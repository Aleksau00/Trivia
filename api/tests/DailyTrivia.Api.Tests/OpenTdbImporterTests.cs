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
        ],
        [
            Q("multiple", "easy", "General Knowledge", "How many legs does a spider have?", "8", "6", "10", "12"),
        ]);

        var first = await ImportAsync(api);

        Assert.Equal(3, first.Imported);
        Assert.Equal(1, first.ImportedUnassigned); // General Knowledge waits for a topic (ADR 0003)
        Assert.Equal(1, first.Duplicates); // the near-identical Belgrade question
        Assert.Equal(1, first.Invalid); // "All of the above"
        Assert.Equal(["Brain Teasers"], first.UnmappedCategories);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var imported = await db.Questions.Include(q => q.Options)
                .Where(q => q.Origin == ContentOrigin.OpenTdb && q.TopicId == 3)
                .ToListAsync(Ct);
            Assert.Equal(2, imported.Count);
            Assert.All(imported, q =>
            {
                Assert.Equal(QuestionStatus.Draft, q.Status);
                Assert.Equal(OpenTdbMapping.Attribution, q.Attribution);
                Assert.Equal(3, q.TopicId);
            });
            Assert.Contains(imported, q => q.Prompt == "Mount Everest is in Nepal & China.");
            Assert.Null((await db.Questions.SingleAsync(q => q.Prompt == "How many legs does a spider have?", Ct)).TopicId);
        }

        // Running it again imports nothing new.
        var second = await ImportAsync(new FakeOpenTdb(api.Questions, api.GeneralKnowledge));
        Assert.Equal(0, second.Imported);
        Assert.Equal(4, second.Duplicates);
    }

    [Fact]
    public async Task Imports_only_the_chosen_categories_and_checks_unassigned_ones_against_every_topic()
    {
        factory.SkipIfUnavailable();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Questions.Add(new Question
            {
                TopicId = 7,
                Prompt = "Lake Baikal is the deepest lake in the world.",
                Explanation = string.Empty,
                Type = QuestionType.TrueFalse,
                Options = [new() { Text = "True", IsCorrect = true }, new() { Text = "False", SortOrder = 1 }],
            });
            await db.SaveChangesAsync(Ct);
        }

        var api = new FakeOpenTdb(
            [Q("multiple", "easy", "Geography", "Which is the longest river in Africa?", "Nile", "Congo", "Niger", "Zambezi")],
            [
                Q("multiple", "easy", "General Knowledge", "What colour is a ripe banana?", "Yellow", "Blue", "Red", "Purple"),
                Q("boolean", "easy", "General Knowledge", "Lake Baikal is the deepest lake in the world!", "True", "False"),
            ]);

        var report = await ImportAsync(api, new OpenTdbImportOptions { Categories = ["general knowledge", "Nope"] });

        Assert.Equal(1, report.Imported); // the banana; Geography wasn't asked for
        Assert.Equal(1, report.ImportedUnassigned);
        Assert.Equal(1, report.Duplicates); // Baikal matches a question in another topic
        Assert.Equal(["Nope"], report.UnknownCategories);
    }

    [Fact]
    public async Task Fetches_the_last_partial_batch_of_a_category()
    {
        factory.SkipIfUnavailable();
        // 7 questions: after the first 50-question request fails, the importer must step down to fetch them all.
        var api = new CountingOpenTdb([.. Enumerable.Range(1, 7).Select(i =>
            Q("multiple", "easy", "Mythology", $"Which god of mythology number {i} rules the sea?", "Poseidon", "Zeus", "Hades", "Ares"))]);

        var report = await ImportAsync(api, new OpenTdbImportOptions { MaxPerCategory = 500, DryRun = true });

        Assert.Equal(7, report.Imported);
    }

    private async Task<OpenTdbImportReport> ImportAsync(HttpMessageHandler api, OpenTdbImportOptions? options = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        using var http = new HttpClient(api) { BaseAddress = OpenTdbClient.DefaultBaseAddress };
        var importer = new OpenTdbImporter(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            new OpenTdbClient(http, TimeSpan.Zero),
            TimeProvider.System,
            NullLogger<OpenTdbImporter>.Instance);
        return await importer.ImportAsync(options ?? new OpenTdbImportOptions(), Ct);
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

/// <summary>Behaves like the real API with a session token: asking for more than is left answers "token empty".</summary>
    private sealed class CountingOpenTdb(IReadOnlyList<Dictionary<string, object>> questions) : HttpMessageHandler
    {
        private int _served;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query);
            object body = request.RequestUri.AbsolutePath switch
            {
                "/api_category.php" => new { trivia_categories = new[] { new { id = 20, name = "Mythology" } } },
                "/api_token.php" => new { response_code = 0, token = "test-token" },
                _ when int.Parse(query["amount"]!, System.Globalization.CultureInfo.InvariantCulture) is var amount
                    && amount <= questions.Count - _served
                    => new { response_code = 0, results = questions.Skip((_served += amount) - amount).Take(amount).ToArray() },
                _ => new { response_code = 4, results = Array.Empty<object>() },
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            });
        }
    }

    /// <summary>Serves one batch per category (Geography, General Knowledge), then reports the token as used up.</summary>
    private sealed class FakeOpenTdb(
        IReadOnlyList<Dictionary<string, object>> questions,
        IReadOnlyList<Dictionary<string, object>>? generalKnowledge = null) : HttpMessageHandler
    {
        private readonly HashSet<string> _served = [];

        public IReadOnlyList<Dictionary<string, object>> Questions => questions;

        public IReadOnlyList<Dictionary<string, object>> GeneralKnowledge => generalKnowledge ?? [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            object body = path switch
            {
                "/api_category.php" => new
                {
                    trivia_categories = new[]
                    {
                        new { id = 9, name = "General Knowledge" },
                        new { id = 22, name = "Geography" },
                        new { id = 99, name = "Brain Teasers" },
                    },
                },
                "/api_token.php" => new { response_code = 0, token = "test-token" },
                "/api.php" when Category(request) is "22" && _served.Add("22")
                    => new { response_code = 0, results = questions },
                "/api.php" when Category(request) is "9" && GeneralKnowledge.Count > 0 && _served.Add("9")
                    => new { response_code = 0, results = GeneralKnowledge },
                _ => new { response_code = 4, results = Array.Empty<object>() },
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            });
        }

        private static string? Category(HttpRequestMessage request) =>
            System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["category"];
    }
}
