using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Learning.DTOs;
using Domain.Identity.ValueObjects;

namespace API.Tests;

public class LearningEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public LearningEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<Application.Features.Identity.DTOs.AuthResponse> NewLearnerAsync()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        return await _client.SignUpLearnerAsync(section.JoinCode);
    }

    private Task<HttpResponseMessage> PostAsync(string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Activity_view_never_contains_answers()
    {
        var teacher = await _client.SignUpTeacherAsync();

        var list = await _client.GetWithTokenAsync("/api/v1/activities", teacher.AccessToken);
        var one = await _client.GetWithTokenAsync("/api/v1/activities/crop-watering", teacher.AccessToken);
        var json = await one.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        Assert.DoesNotContain("answerKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("feedback", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Right.", json);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync("/api/v1/activities/nope", teacher.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Learner_runs_an_activity_and_the_server_scores_it()
    {
        var learner = await NewLearnerAsync();
        var attempt = (await (await PostAsync("/api/v1/activities/crop-watering/attempts", learner.AccessToken))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;
        var url = $"/api/v1/attempts/{attempt.Id}/decisions";

        // A client claiming "isCorrect" gets nothing for it: only the option ids count.
        var cheat = await PostAsync(url, learner.AccessToken,
            new { decisionPointId = "wilting-dry", optionIds = new[] { "wait" }, isCorrect = true, points = 999 });
        var good = await PostAsync(url, learner.AccessToken, new { decisionPointId = "best-time", optionIds = new[] { "morning" } });
        var last = await PostAsync(url, learner.AccessToken,
            new { decisionPointId = "overwatering-signs", optionIds = new[] { "yellow", "soggy", "mushy" } });
        var retry = await PostAsync(url, learner.AccessToken, new { decisionPointId = "best-time", optionIds = new[] { "morning" } });

        var cheatResult = (await cheat.Content.ReadFromJsonAsync<DecisionResultResponse>())!;
        Assert.False(cheatResult.Answer.IsCorrect);
        Assert.Equal(0, cheatResult.PointsAwarded);
        Assert.Equal(5, (await good.Content.ReadFromJsonAsync<DecisionResultResponse>())!.PointsAwarded);
        var lastResult = (await last.Content.ReadFromJsonAsync<DecisionResultResponse>())!;
        Assert.True(lastResult.AttemptCompleted);
        Assert.Equal(10, lastResult.CompletionBonusAwarded);
        Assert.True((await retry.Content.ReadFromJsonAsync<DecisionResultResponse>())!.IsReplay);

        var points = _factory.Learners.Items.Single(l => l.Id == new LearnerId(learner.User.Id)).Points;
        Assert.Equal(5 + 5 + 10, points);
        var me = await _client.GetWithTokenAsync("/api/v1/me", learner.AccessToken);
        Assert.Contains("\"points\":20", await me.Content.ReadAsStringAsync());

        var view = (await (await _client.GetWithTokenAsync($"/api/v1/attempts/{attempt.Id}", learner.AccessToken))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;
        Assert.Equal("Completed", view.Status);
        Assert.Equal(3, view.Answers.Count);
    }

    [Fact]
    public async Task Bad_input_and_access_are_refused()
    {
        var ana = await NewLearnerAsync();
        var ben = await NewLearnerAsync();
        var teacher = await _client.SignUpTeacherAsync();
        var attempt = (await (await PostAsync("/api/v1/activities/crop-weeds/attempts", ana.AccessToken))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;
        var url = $"/api/v1/attempts/{attempt.Id}/decisions";

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(url, ana.AccessToken, new { decisionPointId = "why-weed", optionIds = Array.Empty<string>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(url, ana.AccessToken, new { decisionPointId = "why-weed", optionIds = new[] { "made-up" } })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(url, ben.AccessToken, new { decisionPointId = "why-weed", optionIds = new[] { "compete" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync("/api/v1/activities/crop-weeds/attempts", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(url, null, new { decisionPointId = "why-weed", optionIds = new[] { "compete" } })).StatusCode);
    }
}
