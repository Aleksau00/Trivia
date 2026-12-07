using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace DailyTrivia.Infrastructure.ContentPipeline;

/// <summary>Open Trivia DB API response codes (https://opentdb.com/api_config.php).</summary>
public enum OpenTdbResponseCode
{
    Success = 0,
    NoResults = 1,
    InvalidParameter = 2,
    TokenNotFound = 3,
    TokenEmpty = 4,
    RateLimit = 5,
}

public sealed record OpenTdbCategory(int Id, string Name);

public sealed record OpenTdbQuestion(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("difficulty")] string Difficulty,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("question")] string Question,
    [property: JsonPropertyName("correct_answer")] string CorrectAnswer,
    [property: JsonPropertyName("incorrect_answers")] IReadOnlyList<string> IncorrectAnswers);

/// <summary>
/// A small client for the public Open Trivia DB API. Text is requested URL-encoded (RFC 3986), the cleanest of its
/// encodings to decode. The API allows one request per 5 seconds per address, so calls are spaced out.
/// </summary>
public sealed class OpenTdbClient(HttpClient http, TimeSpan requestInterval)
{
    public static readonly Uri DefaultBaseAddress = new("https://opentdb.com/");

    /// <summary>The largest batch the API returns.</summary>
    public const int MaxBatchSize = 50;

    private DateTimeOffset _nextRequestAt = DateTimeOffset.MinValue;

    public async Task<IReadOnlyList<OpenTdbCategory>> GetCategoriesAsync(CancellationToken ct)
    {
        var response = await GetAsync<CategoryResponse>("api_category.php", ct);
        return [.. response.Categories.Select(c => new OpenTdbCategory(c.Id, c.Name))];
    }

    /// <summary>A session token makes the API return each question at most once.</summary>
    public async Task<string> RequestTokenAsync(CancellationToken ct)
    {
        var response = await GetAsync<TokenResponse>("api_token.php?command=request", ct);
        return response.ResponseCode == OpenTdbResponseCode.Success && !string.IsNullOrEmpty(response.Token)
            ? response.Token
            : throw new InvalidOperationException($"Open Trivia DB did not issue a session token (code {response.ResponseCode}).");
    }

    /// <summary>Fetches up to <paramref name="amount"/> questions, decoded, or a response code when there are none.</summary>
    public async Task<(OpenTdbResponseCode Code, IReadOnlyList<OpenTdbQuestion> Questions)> GetQuestionsAsync(
        int categoryId, int amount, string token, CancellationToken ct)
    {
        var path = $"api.php?amount={Math.Clamp(amount, 1, MaxBatchSize)}&category={categoryId}"
            + $"&token={Uri.EscapeDataString(token)}&encode=url3986";
        var response = await GetAsync<QuestionResponse>(path, ct);
        return (response.ResponseCode, [.. (response.Results ?? []).Select(Decode)]);
    }

    private static OpenTdbQuestion Decode(OpenTdbQuestion q) => new(
        Uri.UnescapeDataString(q.Type),
        Uri.UnescapeDataString(q.Difficulty),
        Uri.UnescapeDataString(q.Category),
        Uri.UnescapeDataString(q.Question),
        Uri.UnescapeDataString(q.CorrectAnswer),
        [.. q.IncorrectAnswers.Select(Uri.UnescapeDataString)]);

    private async Task<T> GetAsync<T>(string path, CancellationToken ct)
    {
        var wait = _nextRequestAt - DateTimeOffset.UtcNow;
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, ct);
        }

        try
        {
            return await http.GetFromJsonAsync<T>(path, ct)
                ?? throw new InvalidOperationException($"Open Trivia DB returned an empty response for '{path}'.");
        }
        finally
        {
            _nextRequestAt = DateTimeOffset.UtcNow + requestInterval;
        }
    }

    private sealed record CategoryResponse(
        [property: JsonPropertyName("trivia_categories")] IReadOnlyList<CategoryItem> Categories);

    private sealed record CategoryItem(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("name")] string Name);

    private sealed record TokenResponse(
        [property: JsonPropertyName("response_code")] OpenTdbResponseCode ResponseCode,
        [property: JsonPropertyName("token")] string? Token);

    private sealed record QuestionResponse(
        [property: JsonPropertyName("response_code")] OpenTdbResponseCode ResponseCode,
        [property: JsonPropertyName("results")] IReadOnlyList<OpenTdbQuestion>? Results);
}
