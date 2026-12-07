using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DailyTrivia.Api.Auth;
using DailyTrivia.Api.Features.Auth;
using DailyTrivia.Api.Features.Daily;
using DailyTrivia.Api.Features.Profile;
using DailyTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DailyTrivia.Api.Tests.Infrastructure;

/// <summary>A guest player driving the API over HTTP, as the mobile app does.</summary>
public sealed class TestPlayer(ApiFactory factory, HttpClient http, AuthTokensDto tokens) : IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public AuthTokensDto Tokens { get; } = tokens;

    public HttpClient Http { get; } = http;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<TestPlayer> CreateAsync(ApiFactory factory, string timeZone = "UTC", params int[] interests)
    {
        var http = factory.CreateClient();
        var response = await http.PostAsJsonAsync("/api/auth/guest", new CreateGuestRequest(timeZone), Json, Ct);
        response.EnsureSuccessStatusCode();
        var tokens = (await response.Content.ReadFromJsonAsync<AuthTokensDto>(Json, Ct))!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        var player = new TestPlayer(factory, http, tokens);
        if (interests.Length > 0)
        {
            (await player.PutAsync("/api/me/interests", new UpdateInterestsRequest(interests))).EnsureSuccessStatusCode();
        }

        return player;
    }

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url, Ct);

    public Task<HttpResponseMessage> PostAsync<T>(string url, T body) => Http.PostAsJsonAsync(url, body, Json, Ct);

    public Task<HttpResponseMessage> PutAsync<T>(string url, T body) => Http.PutAsJsonAsync(url, body, Json, Ct);

    public async Task<T> GetOkAsync<T>(string url) => await ReadOkAsync<T>(await GetAsync(url));

    public async Task<T> PostOkAsync<T>(string url, object body) => await ReadOkAsync<T>(await PostAsync(url, body));

    public Task<DailyTodayDto> StartAsync() => PostOkAsync<DailyTodayDto>("/api/daily/today/start", new { });

    public Task<DailyQuestionDto> QuestionAsync() => GetOkAsync<DailyQuestionDto>("/api/daily/today/question");

    public Task<AnswerResultDto> AnswerAsync(int slotIndex, int? optionIndex) =>
        PostOkAsync<AnswerResultDto>("/api/daily/today/answer", new SubmitAnswerRequest(slotIndex, optionIndex));

    /// <summary>Looks up the correct option's index for a slot straight from the database (tests only).</summary>
    public async Task<int> CorrectOptionIndexAsync(int slotIndex)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var slot = await db.DailyAttemptSlots
            .Where(s => s.SlotIndex == slotIndex && db.DailyAttempts.Any(a => a.Id == s.AttemptId && a.UserId == Tokens.UserId))
            .SingleAsync(Ct);
        var correctId = await db.QuestionOptions
            .Where(o => o.QuestionId == slot.QuestionId && o.IsCorrect)
            .Select(o => o.Id)
            .SingleAsync(Ct);
        return slot.OptionOrder.IndexOf(correctId);
    }

    public static async Task<T> ReadOkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Expected 200 but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        return (await response.Content.ReadFromJsonAsync<T>(Json, Ct))!;
    }

    /// <summary>Asserts a problem response with the given status and machine-readable code.</summary>
    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == status, $"Expected {(int)status} but got {(int)response.StatusCode}: {body}");
        if (code is not null)
        {
            using var problem = JsonDocument.Parse(body);
            Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        }
    }

    public void Dispose() => Http.Dispose();
}
