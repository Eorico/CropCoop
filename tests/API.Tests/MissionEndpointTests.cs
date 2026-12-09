using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Gamification.Commands.ClaimBadge;
using Application.Features.Gamification.Queries.GetBadges;
using Application.Features.Learning.DTOs;
using Application.Features.Missions.DTOs;

namespace API.Tests;

public class MissionEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public MissionEndpointTests(ApiFactory factory) => _client = factory.CreateClient();

    private Task<HttpResponseMessage> PostAsync(string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task PlayWateringAsync(string token, bool challenge = false)
    {
        var attempt = (await (await PostAsync($"/api/v1/activities/crop-watering/attempts{(challenge ? "?mode=challenge" : "")}", token))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;
        foreach (var d in attempt.Activity.DecisionPoints)
            await PostAsync($"/api/v1/attempts/{attempt.Id}/decisions", token,
                new { decisionPointId = d.Id, optionIds = d.Options.Select(o => o.Id).Take(1).ToArray() });
    }

    [Fact]
    public async Task A_teacher_assigns_a_mission_and_a_learner_completes_it_once()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = (await _client.SignUpLearnerAsync(section.JoinCode)).AccessToken;
        var otherTeacher = (await _client.SignUpTeacherAsync()).AccessToken;
        var body = new { title = "Water wise", goals = new[] { new { kind = "CompleteActivity", code = "crop-watering", count = 1 } }, rewardPoints = 10 };

        var byLearner = await PostAsync($"/api/v1/teacher/sections/{section.Id}/missions", learner, body);
        var byStranger = await PostAsync($"/api/v1/teacher/sections/{section.Id}/missions", otherTeacher, body);
        var bad = await PostAsync($"/api/v1/teacher/sections/{section.Id}/missions", teacher.AccessToken,
            new { title = "x", goals = Array.Empty<object>(), rewardPoints = 999 });
        var mission = (await (await PostAsync($"/api/v1/teacher/sections/{section.Id}/missions", teacher.AccessToken, body))
            .Content.ReadFromJsonAsync<TeacherMissionResponse>())!;

        var early = await PostAsync($"/api/v1/missions/{mission.Id}/complete", learner);
        await PlayWateringAsync(learner);
        var mine = (await (await _client.GetWithTokenAsync("/api/v1/missions", learner)).Content.ReadFromJsonAsync<List<MissionResponse>>())!;
        var done = (await (await PostAsync($"/api/v1/missions/{mission.Id}/complete", learner)).Content.ReadFromJsonAsync<CompleteMissionResponse>())!;
        var again = (await (await PostAsync($"/api/v1/missions/{mission.Id}/complete", learner)).Content.ReadFromJsonAsync<CompleteMissionResponse>())!;
        var report = (await (await _client.GetWithTokenAsync($"/api/v1/teacher/sections/{section.Id}/missions", teacher.AccessToken))
            .Content.ReadFromJsonAsync<List<TeacherMissionResponse>>())!;
        var closed = await PostAsync($"/api/v1/teacher/missions/{mission.Id}/close", teacher.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, byLearner.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.True(Assert.Single(mine).CanComplete);
        Assert.Equal((10, false), (done.PointsAwarded, done.IsReplay));
        Assert.True(again.IsReplay);
        Assert.Equal((1, 1), (report.Single().CompletedCount, report.Single().LearnerCount));
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
    }

    [Fact]
    public async Task Challenges_report_a_medal_and_badges_are_claimed_once()
    {
        var section = await _client.CreateSectionAsync((await _client.SignUpTeacherAsync()).AccessToken);
        var learner = (await _client.SignUpLearnerAsync(section.JoinCode)).AccessToken;

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("/api/v1/badges/first-lesson/claim", learner)).StatusCode);
        await PlayWateringAsync(learner, challenge: true);
        var attempt = (await (await PostAsync("/api/v1/activities/crop-watering/attempts?mode=challenge", learner))
            .Content.ReadFromJsonAsync<AttemptResponse>())!;   // a new challenge attempt shows the medal times
        var badges = (await (await _client.GetWithTokenAsync("/api/v1/badges", learner)).Content.ReadFromJsonAsync<List<BadgeResponse>>())!;
        var claim = (await (await PostAsync("/api/v1/badges/first-lesson/claim", learner)).Content.ReadFromJsonAsync<ClaimBadgeResponse>())!;
        var again = (await (await PostAsync("/api/v1/badges/first-lesson/claim", learner)).Content.ReadFromJsonAsync<ClaimBadgeResponse>())!;

        Assert.Equal("Challenge", attempt.Mode);
        Assert.True(attempt.Challenge!.GoldSeconds > 0);
        Assert.Equal("Earned", badges.Single(b => b.Code == "first-lesson").Status);
        Assert.Equal((5, false, true), (claim.PointsAwarded, claim.IsReplay, again.IsReplay));
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync("/api/v1/badges/nope/claim", learner)).StatusCode);
    }
}
