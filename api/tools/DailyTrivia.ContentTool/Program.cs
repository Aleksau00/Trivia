using System.Globalization;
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
          dotnet run --project api/tools/DailyTrivia.ContentTool -- import-opentdb [options]

        Commands:
          import-opentdb    Import Open Trivia DB questions as drafts for review in the admin app.

        Options:
          --per-category N  Most questions to take from each source category (default 50).
          --similarity X    Near-duplicate threshold, 0-1 (default 0.8).
          --dry-run         Fetch and check, but save nothing.

        The database must be running and migrated: start it with 'docker compose up -d' and run the API once.
        The connection string comes from appsettings.json, user secrets or ConnectionStrings__DailyTrivia.
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return 0;
        }

        if (args[0] != "import-opentdb")
        {
            await Console.Error.WriteLineAsync($"Unknown command '{args[0]}'.\n\n{Usage}");
            return 2;
        }

        if (!TryParseImportOptions(args[1..], out var options, out var error))
        {
            await Console.Error.WriteLineAsync($"{error}\n\n{Usage}");
            return 2;
        }

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);
        var connectionString = builder.Configuration.GetConnectionString("DailyTrivia");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await Console.Error.WriteLineAsync("Connection string 'DailyTrivia' is not configured.");
            return 1;
        }

        builder.Services.AddInfrastructure(connectionString);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(_ => new OpenTdbClient(CreateHttpClient(), TimeSpan.FromSeconds(5.5)));
        builder.Services.AddScoped<OpenTdbImporter>();

        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            await Console.Error.WriteLineAsync("The database is missing migrations. Run the API once to apply them, then try again.");
            return 1;
        }

        Console.WriteLine($"Importing from Open Trivia DB (up to {options.MaxPerCategory} per category"
            + (options.DryRun ? ", dry run" : string.Empty) + "). The API allows one request every 5 seconds, so this takes a while.");
        var report = await scope.ServiceProvider.GetRequiredService<OpenTdbImporter>().ImportAsync(options, CancellationToken.None);
        PrintReport(report, options);
        return 0;
    }

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient { BaseAddress = OpenTdbClient.DefaultBaseAddress, Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("DailyTriviaContentTool/1.0");
        return http;
    }

    private static void PrintReport(OpenTdbImportReport report, OpenTdbImportOptions options)
    {
        Console.WriteLine();
        Console.WriteLine(options.DryRun ? "Would import:" : "Imported as drafts:");
        foreach (var topic in TopicCatalog.LaunchTopics)
        {
            Console.WriteLine($"  {topic.Name,-20} {report.ImportedPerTopic.GetValueOrDefault(topic.Id),5}");
        }

        Console.WriteLine($"  {"Total",-20} {report.Imported,5}");
        Console.WriteLine($"Skipped: {report.Duplicates} duplicates, {report.Invalid} that break the content rules.");
        if (report.UnmappedCategories.Count > 0)
        {
            Console.WriteLine($"Source categories with no topic (not imported): {string.Join(", ", report.UnmappedCategories)}.");
        }

        if (!options.DryRun && report.Imported > 0)
        {
            Console.WriteLine("Next: add explanations and approve them in the admin app's review queue.");
        }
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
