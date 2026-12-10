using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DailyTrivia.Api.Features.Admin;
using DailyTrivia.Api.Tests.Infrastructure;
using DailyTrivia.Domain.Content;

namespace DailyTrivia.Api.Tests;

/// <summary>Admin sign-in and the question bank (PRD §11.2, §11.6).</summary>
public class AdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_sign_in_rejects_a_wrong_password()
    {
        factory.SkipIfUnavailable();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/admin/auth/login", new AdminLoginRequest(ApiFactory.AdminEmail, "wrong"), Ct);

        await TestHttp.AssertProblemAsync(response, HttpStatusCode.Unauthorized, "invalid_credentials");
    }

    [Fact]
    public async Task Admin_endpoints_need_a_signed_in_admin()
    {
        factory.SkipIfUnavailable();
        using var anonymous = factory.CreateClient();
        using var admin = await AdminClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/stats", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/stats", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_question_goes_from_draft_to_approved_once_it_is_complete()
    {
        factory.SkipIfUnavailable();
        using var admin = await AdminClientAsync();

        var invalid = Request(options: [new("A", true), new("B", false), new("C", false)]);
        await TestHttp.AssertProblemAsync(
            await admin.PostAsJsonAsync("/api/admin/questions", invalid, TestHttp.Json, Ct), HttpStatusCode.BadRequest);

        var created = await admin.PostAsJsonAsync("/api/admin/questions", Request(explanation: ""), TestHttp.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = (await created.Content.ReadFromJsonAsync<AdminQuestionDto>(TestHttp.Json, Ct))!;
        Assert.Equal(QuestionStatus.Draft, draft.Status);
        Assert.Equal(ContentOrigin.Manual, draft.Origin);

        // Approval needs an explanation (PRD §11.1).
        var approve = new ChangeStatusRequest(QuestionStatus.Approved);
        await TestHttp.AssertProblemAsync(
            await admin.PostAsJsonAsync($"/api/admin/questions/{draft.Id}/status", approve, TestHttp.Json, Ct),
            HttpStatusCode.BadRequest);

        var edited = await TestHttp.ReadOkAsync<AdminQuestionDto>(
            await admin.PutAsJsonAsync($"/api/admin/questions/{draft.Id}", Request(), TestHttp.Json, Ct));
        Assert.Equal(draft.Options.Select(o => o.Id), edited.Options.Select(o => o.Id));

        var approved = await TestHttp.ReadOkAsync<AdminQuestionDto>(
            await admin.PostAsJsonAsync($"/api/admin/questions/{draft.Id}/status", approve, TestHttp.Json, Ct));
        Assert.Equal(QuestionStatus.Approved, approved.Status);

        var page = await TestHttp.ReadOkAsync<QuestionPageDto>(
            await admin.GetAsync("/api/admin/questions?status=approved&search=zebra%20stripes&topicId=7", Ct));
        Assert.Equal(draft.Id, Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task The_review_queue_lists_drafts_oldest_first()
    {
        factory.SkipIfUnavailable();
        using var admin = await AdminClientAsync();
        foreach (var prompt in new[] { "Queue question one?", "Queue question two?" })
        {
            var response = await admin.PostAsJsonAsync("/api/admin/questions", Request(prompt: prompt), TestHttp.Json, Ct);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var page = await TestHttp.ReadOkAsync<QuestionPageDto>(
            await admin.GetAsync("/api/admin/questions?status=draft&status=inReview&sort=oldest&search=queue%20question", Ct));

        Assert.Equal(["Queue question one?", "Queue question two?"], page.Items.Select(q => q.Prompt));
        Assert.All(page.Items, q => Assert.Equal(QuestionStatus.Draft, q.Status));
    }

    [Fact]
    public async Task A_question_can_change_to_another_type()
    {
        factory.SkipIfUnavailable();
        using var admin = await AdminClientAsync();
        var created = await admin.PostAsJsonAsync(
            "/api/admin/questions", Request(prompt: "Zebras can sleep standing up."), TestHttp.Json, Ct);
        var question = (await created.Content.ReadFromJsonAsync<AdminQuestionDto>(TestHttp.Json, Ct))!;

        var reshaped = Request(prompt: question.Prompt, options: [new("True", true), new("False", false)])
            with { Type = QuestionType.TrueFalse };
        var edited = await TestHttp.ReadOkAsync<AdminQuestionDto>(
            await admin.PutAsJsonAsync($"/api/admin/questions/{question.Id}", reshaped, TestHttp.Json, Ct));

        Assert.Equal(QuestionType.TrueFalse, edited.Type);
        Assert.Equal(["True", "False"], edited.Options.Select(o => o.Text));
    }

    [Fact]
    public async Task Stats_count_questions_per_topic()
    {
        factory.SkipIfUnavailable();
        using var admin = await AdminClientAsync();

        var stats = await TestHttp.ReadOkAsync<ContentStatsDto>(await admin.GetAsync("/api/admin/stats", Ct));

        Assert.Equal(8, stats.Topics.Count);
        Assert.True(stats.ApprovedTotal >= 48);
        Assert.All(stats.Topics, t => Assert.True(t.Approved >= 6)); // the dev seed: 2 per difficulty
    }

    [Fact]
    public async Task A_question_without_a_topic_can_be_a_draft_but_not_approved()
    {
        factory.SkipIfUnavailable();
        using var admin = await AdminClientAsync();
        var request = Request(prompt: "How many hearts does an octopus have?") with { TopicId = null };

        var created = await admin.PostAsJsonAsync("/api/admin/questions", request, TestHttp.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = (await created.Content.ReadFromJsonAsync<AdminQuestionDto>(TestHttp.Json, Ct))!;
        Assert.Null(draft.TopicId);

        var waiting = await admin.GetFromJsonAsync<QuestionPageDto>("/api/admin/questions?unassigned=true", TestHttp.Json, Ct);
        Assert.Contains(waiting!.Items, q => q.Id == draft.Id);
        Assert.All(waiting.Items, q => Assert.Null(q.TopicId));
        var stats = await admin.GetFromJsonAsync<ContentStatsDto>("/api/admin/stats", TestHttp.Json, Ct);
        Assert.True(stats!.Unassigned >= 1);

        var approve = new ChangeStatusRequest(QuestionStatus.Approved);
        await TestHttp.AssertProblemAsync(
            await admin.PostAsJsonAsync($"/api/admin/questions/{draft.Id}/status", approve, TestHttp.Json, Ct),
            HttpStatusCode.BadRequest);

        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(
            $"/api/admin/questions/{draft.Id}", request with { TopicId = 7 }, TestHttp.Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync(
            $"/api/admin/questions/{draft.Id}/status", approve, TestHttp.Json, Ct)).StatusCode);
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.AdminTokenAsync());
        return client;
    }

    private static SaveQuestionRequest Request(
        string prompt = "How many zebra stripes are unique to each zebra?",
        string explanation = "Every zebra's stripe pattern is unique, like a fingerprint.",
        IReadOnlyList<SaveOptionRequest>? options = null) => new(
        7,
        QuestionType.MultipleChoice,
        Difficulty.Medium,
        prompt,
        explanation,
        "https://en.wikipedia.org/wiki/Zebra",
        options ?? [new("All of them", true), new("None", false), new("Half", false), new("Only the mane", false)]);
}
