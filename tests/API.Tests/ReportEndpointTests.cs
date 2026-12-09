using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Learning.DTOs;
using Application.Features.Reporting.Common;

namespace API.Tests;

public class ReportEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public ReportEndpointTests(ApiFactory factory) => _client = factory.CreateClient();

    private Task<HttpResponseMessage> PostAsync(string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Teachers_get_reports_for_their_own_sections_only_and_they_stay_current()
    {
        var teacher = (await _client.SignUpTeacherAsync()).AccessToken;
        var stranger = (await _client.SignUpTeacherAsync()).AccessToken;
        var section = await _client.CreateSectionAsync(teacher);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);

        var before = (await (await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/report", teacher))
            .Content.ReadFromJsonAsync<SectionReportResponse>())!;

        var attempt = (await (await PostAsync("/api/v1/activities/crop-watering/attempts", learner.AccessToken))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;
        foreach (var d in attempt.Activity.DecisionPoints)
            await PostAsync($"/api/v1/attempts/{attempt.Id}/decisions", learner.AccessToken,
                new { decisionPointId = d.Id, optionIds = new[] { d.Options[0].Id } });

        var after = (await (await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/report", teacher))
            .Content.ReadFromJsonAsync<SectionReportResponse>())!;
        var detail = (await (await _client.GetWithTokenAsync($"/api/v1/teacher/learners/{learner.User.Id}/progress", teacher))
            .Content.ReadFromJsonAsync<LearnerProgressResponse>())!;

        Assert.Equal(0, before.Learners.Single().AttemptsCompleted);
        Assert.Equal(1, after.Learners.Single().AttemptsCompleted);           // the finished attempt cleared the cached report
        Assert.Equal(attempt.Activity.DecisionPoints.Count, detail.RecentAttempts.Single().Answers.Count);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/report", stranger)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync($"/api/v1/teacher/learners/{learner.User.Id}/progress", stranger)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/report", learner.AccessToken)).StatusCode);
    }
}
