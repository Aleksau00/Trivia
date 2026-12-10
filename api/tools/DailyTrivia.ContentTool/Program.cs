using System.Globalization;
using Anthropic;
using DailyTrivia.Domain.Content;
using DailyTrivia.Domain.Topics;
using DailyTrivia.Infrastructure;
using DailyTrivia.Infrastructure.ContentPipeline;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DailyTrivia.ContentTool;

/// <summary>The offline content pipeline (PRD §11.4), run by the developer from the command line.</summary>
internal static class Program
{
    private const string Usage = """
        Daily Trivia content tool

        Usage:
          dotnet run --project api/tools/DailyTrivia.ContentTool -- <command> [options]

        Commands:
          export            Write the questions that ship in the phone app to
                            web/projects/mobile/public/content/questions.json. Commit that file.

          draft-export      Write questions without an explanation to drafts/ for Claude Code to answer.
                            Uses your Claude subscription; the paid API is never called.
            --limit N         Most questions in the file (default 50, at most 200).
            --topic A,B       Only these topics (as for 'enrich').

          draft-import FILE Apply the answers Claude Code wrote, with the same checks as 'enrich' results.

          import-opentdb    Import Open Trivia DB questions as drafts.
            --per-category N  Most questions to take from each source category (default 50).
            --similarity X    Near-duplicate threshold, 0-1 (default 0.8).
            --category A,B    Only these Open Trivia DB categories, e.g. "Mythology,Politics" (default: all).
            --dry-run         Fetch and check, but save nothing.
            General Knowledge questions arrive without a topic; drafting lets Claude choose one.

          enrich            Send questions without an explanation to Claude as one batch (half price; costs money).
                            Claude drafts the explanation and checks the answer, difficulty, topic and options.
                            It shows the estimated and the maximum cost and asks before sending anything.
            --limit N         Most questions in the batch (default 50, at most 200). The batch is spread evenly
                              over topics and difficulties.
            --topic A,B       Only these topics: science, history, geography, arts-literature, entertainment,
                              sports, nature-animals, technology, or unassigned (default: all).
            --effort E        low, medium or high (default medium).
            --max-tokens N    Output cap per question, thinking included (default 4000, 1000-16000).
                              It sets the maximum cost; an answer that hits it is retried in the next batch.
            --now             Skip the batch queue: answers arrive within minutes and are saved as they come, with no
                              'collect' step. Uses Claude Sonnet 5.5 at the standard price, about the same per question.
            --yes             Send without asking (for scripts).
            --dry-run         Show the count, the cost estimate and one sample prompt; call nothing.

          collect           Apply finished batches: explanations and notes go in, drafts move to "in review".
            --wait            Keep checking every minute until every batch has finished.

        The database must be running and migrated: start it with 'docker compose up -d' and run the API once.
        The connection string comes from appsettings.json, user secrets or ConnectionStrings__DailyTrivia.
        Claude credentials: 'ant auth login', or ANTHROPIC_API_KEY, or the user secret Anthropic:ApiKey.
        """;

    private static readonly TimeSpan CollectPollInterval = TimeSpan.FromMinutes(1);

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        var command = args[0];
        var rest = args[1..];
        if (command is not ("export" or "draft-export" or "draft-import" or "import-opentdb" or "enrich" or "collect"))
        {
            await Console.Error.WriteLineAsync($"Unknown command '{command}'.\n\n{Usage}");
            return 2;
        }

        using var cancel = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancel.Cancel();
        };

        try
        {
            return command switch
            {
                "export" => await ExportAsync(rest, cancel.Token),
                "draft-export" => await DraftExportAsync(rest, cancel.Token),
                "draft-import" => await DraftImportAsync(rest, cancel.Token),
                "import-opentdb" => await ImportAsync(rest, cancel.Token),
                "enrich" => await EnrichAsync(rest, cancel.Token),
                _ => await CollectAsync(rest, cancel.Token),
            };
        }
        catch (OperationCanceledException)
        {
            await Console.Error.WriteLineAsync("Stopped.");
            return 130;
        }
    }

    private static async Task<int> ExportAsync(string[] args, CancellationToken ct)
    {
        if (args.Length > 0)
        {
            await Console.Error.WriteLineAsync($"Unknown or invalid option '{args[0]}'.\n\n{Usage}");
            return 2;
        }

        if (await RepositoryRootAsync() is not { } root)
        {
            return 1;
        }

        using var host = BuildHost(services => services.AddScoped<QuestionExporter>());
        if (host is null)
        {
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        if (!await IsMigratedAsync(scope))
        {
            return 1;
        }

        var bank = await scope.ServiceProvider.GetRequiredService<QuestionExporter>().BuildAsync(ct);
        if (bank.Questions.Count == 0)
        {
            await Console.Error.WriteLineAsync("No question is ready to ship, so the file was left as it was.");
            return 1;
        }

        var path = Path.Combine(root, "web", "projects", "mobile", "public", "content", "questions.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, QuestionExporter.Serialize(bank), ct);

        Console.WriteLine($"{"Topic",-20} {"easy",6} {"medium",6} {"hard",6}");
        foreach (var topic in bank.Topics)
        {
            var counts = bank.Questions.Where(q => q.TopicId == topic.Id).ToLookup(q => q.Difficulty);
            Console.WriteLine($"{topic.Name,-20} {counts[Difficulty.Easy].Count(),6} {counts[Difficulty.Medium].Count(),6} {counts[Difficulty.Hard].Count(),6}");
        }

        var explained = bank.Questions.Count(q => q.Explanation.Length > 0);
        Console.WriteLine($"Exported {bank.Questions.Count} questions, {explained} with an explanation, to {path}");
        Console.WriteLine("Commit the file; the next app build includes it.");
        return 0;
    }

    private static async Task<int> DraftExportAsync(string[] args, CancellationToken ct)
    {
        if (!TryParseDraftOptions(args, out var options, out var error))
        {
            await Console.Error.WriteLineAsync($"{error}\n\n{Usage}");
            return 2;
        }

        if (await RepositoryRootAsync() is not { } root)
        {
            return 1;
        }

        using var host = BuildHost(AddDrafting);
        if (host is null)
        {
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        if (!await IsMigratedAsync(scope))
        {
            return 1;
        }

        var questions = await scope.ServiceProvider.GetRequiredService<QuestionEnricher>().PickForDraftingAsync(options, ct);
        if (questions.Count == 0)
        {
            Console.WriteLine("No questions need drafting: every one has an explanation or has been checked.");
            return 0;
        }

        var name = "batch-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var folder = Path.Combine(root, "drafts");
        Directory.CreateDirectory(folder);
        var answers = $"drafts/{name}.answers.json";
        await File.WriteAllTextAsync(Path.Combine(folder, $"{name}.md"), DraftFile.Questions(questions, answers), ct);

        Console.WriteLine($"Wrote {questions.Count} questions to drafts/{name}.md");
        Console.WriteLine($"Ask Claude Code to answer them into {answers}, then run 'draft-import {answers}'.");
        return 0;
    }

    private static async Task<int> DraftImportAsync(string[] args, CancellationToken ct)
    {
        if (args is not [var file])
        {
            await Console.Error.WriteLineAsync($"Give the answers file to import.\n\n{Usage}");
            return 2;
        }

        IReadOnlyDictionary<int, string> answers;
        try
        {
            answers = DraftFile.ReadAnswers(await File.ReadAllTextAsync(file, ct));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            await Console.Error.WriteLineAsync($"Couldn't read '{file}': {ex.Message}");
            return 1;
        }

        using var host = BuildHost(AddDrafting);
        if (host is null)
        {
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        if (!await IsMigratedAsync(scope))
        {
            return 1;
        }

        var report = await scope.ServiceProvider.GetRequiredService<QuestionEnricher>().ApplyDraftsAsync(answers, ct);
        Console.WriteLine($"Applied {report.Enriched} of {answers.Count} answers.");
        if (report.Disagreements > 0)
        {
            Console.WriteLine($"  Claude doubts the marked answer on {report.Disagreements}; those stay out of the app unless you approve them.");
        }

        if (report.Rejected > 0)
        {
            Console.WriteLine($"  {report.Rejected} were invalid (see the warnings above) and can be drafted again.");
        }

        var skipped = answers.Count - report.Enriched - report.Rejected;
        if (skipped > 0)
        {
            Console.WriteLine($"  {skipped} skipped: no such question, or it was already checked or decided.");
        }

        Console.WriteLine("Next: run 'export' to put them in the app.");
        return 0;
    }

    /// <summary>The nearest folder, from here upwards, that holds the web workspace.</summary>
    private static async Task<string?> RepositoryRootAsync()
    {
        for (var folder = new DirectoryInfo(Environment.CurrentDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "web", "angular.json")))
            {
                return folder.FullName;
            }
        }

        await Console.Error.WriteLineAsync("Run this from inside the repository.");
        return null;
    }

    private static async Task<int> ImportAsync(string[] args, CancellationToken ct)
    {
        if (!TryParseImportOptions(args, out var options, out var error))
        {
            await Console.Error.WriteLineAsync($"{error}\n\n{Usage}");
            return 2;
        }

        using var host = BuildHost(services =>
        {
            services.AddSingleton(_ => new OpenTdbClient(CreateOpenTdbHttpClient(), TimeSpan.FromSeconds(5.5)));
            services.AddScoped<OpenTdbImporter>();
        });
        if (host is null)
        {
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        if (!await IsMigratedAsync(scope))
        {
            return 1;
        }

        Console.WriteLine($"Importing from Open Trivia DB (up to {options.MaxPerCategory} per category"
            + (options.DryRun ? ", dry run" : string.Empty) + "). The API allows one request every 5 seconds, so this takes a while.");
        var report = await scope.ServiceProvider.GetRequiredService<OpenTdbImporter>().ImportAsync(options, ct);
        PrintImportReport(report, options);
        return 0;
    }

    private static async Task<int> EnrichAsync(string[] args, CancellationToken ct)
    {
        if (!TryParseEnrichOptions(args, out var options, out var assumeYes, out var now, out var error))
        {
            await Console.Error.WriteLineAsync($"{error}\n\n{Usage}");
            return 2;
        }

        using var host = BuildHost(AddEnrichment);
        if (host is null)
        {
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        if (!await IsMigratedAsync(scope))
        {
            return 1;
        }

        // Batch and instant mode use different models at different prices (ADR 0002).
        var pricing = now ? "standard prices" : "batch prices";
        var prices = scope.ServiceProvider.GetRequiredService<IConfiguration>()
            .GetSection(now ? "Enrichment:InstantPrices" : "Enrichment:Prices").Get<TokenPrices>() ?? new TokenPrices();
        var enricher = scope.ServiceProvider.GetRequiredService<QuestionEnricher>();
        Task<bool> Ask(EnrichmentEstimate estimate) => Task.FromResult(Confirm(estimate, options, prices, pricing, assumeYes));
        var report = now
            ? await enricher.RunNowAsync(options, prices, Ask, new ConsoleProgress(), ct)
            : await enricher.SubmitAsync(options, prices, Ask, ct);
        if (report.Selected == 0)
        {
            Console.WriteLine("No questions need enrichment: every draft has an explanation or is already in a batch.");
        }
        else if (options.DryRun)
        {
            Console.WriteLine($"Would send {report.Selected} questions to {options.Model} (effort {options.Effort}).");
            PrintEstimate(report.Estimate!, prices, pricing);
            Console.WriteLine("\nSample prompt:\n");
            Console.WriteLine(report.SamplePrompt);
        }
        else if (report.Declined)
        {
            Console.WriteLine("Nothing sent.");
        }
        else if (report.Result is { } result)
        {
            Console.WriteLine();
            PrintCollectReport(result, pricing);
            if (result.Progress.Canceled > 0)
            {
                Console.WriteLine($"  Stopped after the first failures; {result.Progress.Canceled} questions were not sent. See the warnings above.");
            }
        }
        else
        {
            Console.WriteLine($"Sent {report.Selected} questions to {options.Model} as batch {report.BatchId} (effort {options.Effort}).");
            Console.WriteLine("Most batches finish within an hour. Then run 'collect', or 'collect --wait' to wait for it.");
        }

        return 0;
    }

    private static async Task<int> CollectAsync(string[] args, CancellationToken ct)
    {
        var wait = args is ["--wait"];
        if (args.Length > 0 && !wait)
        {
            await Console.Error.WriteLineAsync($"Unknown or invalid option '{args[0]}'.\n\n{Usage}");
            return 2;
        }

        using var host = BuildHost(AddEnrichment);
        if (host is null)
        {
            return 1;
        }

        while (true)
        {
            await using var scope = host.Services.CreateAsyncScope();
            if (!await IsMigratedAsync(scope))
            {
                return 1;
            }

            var reports = await scope.ServiceProvider.GetRequiredService<QuestionEnricher>().CollectAsync(ct);
            if (reports.Count == 0)
            {
                Console.WriteLine("No batches waiting. Start one with 'enrich'.");
                return 0;
            }

            foreach (var report in reports)
            {
                PrintCollectReport(report, "batch prices");
            }

            if (!wait || reports.All(r => r.Collected))
            {
                return 0;
            }

            Console.WriteLine($"Checking again in {CollectPollInterval.TotalMinutes:0} minute(s). Press Ctrl+C to stop; nothing is lost.");
            await Task.Delay(CollectPollInterval, ct);
        }
    }

    /// <summary>Shows what the batch can cost and asks; without a console to ask, only --yes sends.</summary>
    private static bool Confirm(EnrichmentEstimate estimate, EnrichmentSubmitOptions options, TokenPrices prices, string pricing, bool assumeYes)
    {
        Console.WriteLine($"Ready to send {estimate.Questions} questions to {options.Model} (effort {options.Effort}).");
        PrintEstimate(estimate, prices, pricing);
        if (assumeYes)
        {
            return true;
        }

        if (Console.IsInputRedirected)
        {
            Console.WriteLine("Not sent: there is no console to confirm in. Add --yes to send without asking.");
            return false;
        }

        Console.Write("Send them? [y/N] ");
        return Console.ReadLine()?.Trim() is "y" or "Y" or "yes";
    }

    private static void PrintEstimate(EnrichmentEstimate estimate, TokenPrices prices, string pricing)
    {
        var culture = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(culture, $"  Estimated cost: about ${estimate.TypicalCost:0.00} ({estimate.InputTokens:N0} tokens in, about {estimate.TypicalOutputTokens:N0} out)."));
        Console.WriteLine(string.Create(culture, $"  Maximum cost:   ${estimate.MaxCost:0.00}, if every question used its whole cap of {estimate.MaxOutputTokens / Math.Max(1, estimate.Questions):N0} output tokens."));
        Console.WriteLine(string.Create(culture, $"  At ${prices.InputPerMillion} / ${prices.OutputPerMillion} per million tokens in / out ({pricing}; check current pricing)."));
    }

    private static void AddEnrichment(IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            // An explicit key wins; otherwise the SDK reads ANTHROPIC_API_KEY or the 'ant auth login' profile.
            var key = provider.GetRequiredService<IConfiguration>()["Anthropic:ApiKey"];
            // Extra retries ride out a new account's per-minute rate limits (429s) in instant mode.
            return string.IsNullOrWhiteSpace(key)
                ? new AnthropicClient { MaxRetries = 6 }
                : new AnthropicClient { ApiKey = key, MaxRetries = 6 };
        });
        services.AddSingleton<IEnrichmentBatchClient, AnthropicEnrichmentBatchClient>();
        services.AddScoped<QuestionEnricher>();
    }

    private static void AddDrafting(IServiceCollection services)
    {
        services.AddSingleton<IEnrichmentBatchClient, NoApiClient>();
        services.AddScoped<QuestionEnricher>();
    }

    private static IHost? BuildHost(Action<IServiceCollection> configure)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);
        var connectionString = builder.Configuration.GetConnectionString("DailyTrivia");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine("Connection string 'DailyTrivia' is not configured.");
            return null;
        }

        builder.Services.AddInfrastructure(connectionString);
        builder.Services.AddSingleton(TimeProvider.System);
        configure(builder.Services);
        return builder.Build();
    }

    private static async Task<bool> IsMigratedAsync(AsyncServiceScope scope)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            await Console.Error.WriteLineAsync("The database is missing migrations. Run the API once to apply them, then try again.");
            return false;
        }

        return true;
    }

    private static HttpClient CreateOpenTdbHttpClient()
    {
        var http = new HttpClient { BaseAddress = OpenTdbClient.DefaultBaseAddress, Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("DailyTriviaContentTool/1.0");
        return http;
    }

    private static void PrintImportReport(OpenTdbImportReport report, OpenTdbImportOptions options)
    {
        Console.WriteLine();
        Console.WriteLine(options.DryRun ? "Would import:" : "Imported as drafts:");
        foreach (var topic in TopicCatalog.LaunchTopics)
        {
            Console.WriteLine($"  {topic.Name,-20} {report.ImportedPerTopic.GetValueOrDefault(topic.Id),5}");
        }

        if (report.ImportedUnassigned > 0)
        {
            Console.WriteLine($"  {"No topic yet",-20} {report.ImportedUnassigned,5}");
        }

        Console.WriteLine($"  {"Total",-20} {report.Imported,5}");
        Console.WriteLine($"Skipped: {report.Duplicates} duplicates, {report.Invalid} that break the content rules.");
        if (report.UnmappedCategories.Count > 0)
        {
            Console.WriteLine($"Source categories with no topic (not imported): {string.Join(", ", report.UnmappedCategories)}.");
        }

        if (report.UnknownCategories.Count > 0)
        {
            Console.WriteLine($"Open Trivia DB has no category named: {string.Join(", ", report.UnknownCategories)}.");
        }

        if (!options.DryRun && report.Imported > 0)
        {
            Console.WriteLine("Next: run 'export' to put them in the app. 'draft-export' adds explanations.");
        }
    }

    private static void PrintCollectReport(EnrichmentCollectReport report, string pricing)
    {
        var p = report.Progress;
        if (!report.Collected)
        {
            Console.WriteLine($"{report.BatchId}: still running ({p.Processing} processing, {p.Succeeded} done, {p.Errored + p.Expired + p.Canceled} failed).");
            return;
        }

        Console.WriteLine($"{report.BatchId}: enriched {report.Enriched} questions; they are now in the review queue.");
        if (report.Disagreements > 0)
        {
            Console.WriteLine($"  Claude doubts the marked answer on {report.Disagreements} of them: check those first.");
        }

        var failed = report.Failures.Sum(f => f.Value) + report.Rejected;
        if (failed > 0)
        {
            var parts = report.Failures.Select(f => $"{f.Value} {f.Key.ToString().ToLowerInvariant()}")
                .Append(report.Rejected > 0 ? $"{report.Rejected} with an invalid answer" : null)
                .OfType<string>();
            Console.WriteLine($"  Not enriched: {string.Join(", ", parts)}. Run 'enrich' again to retry them.");
        }

        Console.WriteLine($"  Tokens: {report.InputTokens:N0} in, {report.OutputTokens:N0} out ({pricing}).");
    }

    private static bool TryParseImportOptions(string[] args, out OpenTdbImportOptions options, out string error)
    {
        options = new OpenTdbImportOptions();
        error = string.Empty;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--per-category" when i + 1 < args.Length
                    && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var perCategory) && perCategory > 0:
                    options = options with { MaxPerCategory = perCategory };
                    i++;
                    break;
                case "--similarity" when i + 1 < args.Length
                    && double.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var similarity) && similarity is > 0 and <= 1:
                    options = options with { SimilarityThreshold = similarity };
                    i++;
                    break;
                case "--category" when i + 1 < args.Length && SplitList(args[i + 1]) is { Count: > 0 } categories:
                    options = options with { Categories = categories };
                    i++;
                    break;
                case "--dry-run":
                    options = options with { DryRun = true };
                    break;
                default:
                    error = $"Unknown or invalid option '{args[i]}'.";
                    return false;
            }
        }

        return true;
    }

    private static List<string> SplitList(string value) =>
        [.. value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static bool TryParseDraftOptions(string[] args, out EnrichmentSubmitOptions options, out string error)
    {
        options = new EnrichmentSubmitOptions();
        error = string.Empty;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--limit" when i + 1 < args.Length
                    && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var limit) && limit > 0 && limit <= EnrichmentSubmitOptions.MaxLimit:
                    options = options with { Limit = limit };
                    i++;
                    break;
                case "--topic" when i + 1 < args.Length
                    && SplitList(args[i + 1].ToLowerInvariant()) is { Count: > 0 } topics
                    && topics.All(EnrichmentSubmitOptions.IsKnownTopic):
                    options = options with { Topics = topics };
                    i++;
                    break;
                default:
                    error = $"Unknown or invalid option '{args[i]}'.";
                    return false;
            }
        }

        return true;
    }

    private static bool TryParseEnrichOptions(
        string[] args, out EnrichmentSubmitOptions options, out bool assumeYes, out bool now, out string error)
    {
        options = new EnrichmentSubmitOptions();
        assumeYes = false;
        now = false;
        error = string.Empty;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--limit" when i + 1 < args.Length
                    && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var limit) && limit > 0 && limit <= EnrichmentSubmitOptions.MaxLimit:
                    options = options with { Limit = limit };
                    i++;
                    break;
                case "--max-tokens" when i + 1 < args.Length
                    && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var maxTokens)
                    && maxTokens is >= EnrichmentSettings.MinMaxTokens and <= EnrichmentSettings.MaxMaxTokens:
                    options = options with { MaxTokens = maxTokens };
                    i++;
                    break;
                case "--topic" when i + 1 < args.Length
                    && SplitList(args[i + 1].ToLowerInvariant()) is { Count: > 0 } topics
                    && topics.All(EnrichmentSubmitOptions.IsKnownTopic):
                    options = options with { Topics = topics };
                    i++;
                    break;
                case "--yes":
                    assumeYes = true;
                    break;
                case "--now":
                    now = true;
                    options = options with { Model = EnrichmentSettings.InstantModel };
                    break;
                case "--effort" when i + 1 < args.Length && EnrichmentSettings.Efforts.Contains(args[i + 1]):
                    options = options with { Effort = args[i + 1] };
                    i++;
                    break;
                case "--dry-run":
                    options = options with { DryRun = true };
                    break;
                default:
                    error = $"Unknown or invalid option '{args[i]}'.";
                    return false;
            }
        }

        return true;
    }
}

/// <summary>Prints how many questions have been answered, on one line that updates in place.</summary>
internal sealed class ConsoleProgress : IProgress<int>
{
    public void Report(int value) => Console.Write($"\r  Answered {value} so far...");
}
