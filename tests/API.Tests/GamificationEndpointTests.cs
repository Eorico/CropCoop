using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Farms.DTOs;
using Application.Features.Gamification.DTOs;
using Application.Features.Identity.DTOs;
using Domain.Identity.ValueObjects;

namespace API.Tests;

public class GamificationEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public GamificationEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private Task<HttpResponseMessage> PostAsync(string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task<T> GetAsync<T>(string url, string token) =>
        (await (await _client.GetWithTokenAsync(url, token)).Content.ReadFromJsonAsync<T>())!;

    private async Task<(string Token, LearnerId Id)> NewLearnerAsync()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);
        var me = await GetAsync<MeResponse>("/api/v1/me", learner.AccessToken);
        return (learner.AccessToken, new LearnerId(me.Id));
    }

    [Fact]
    public async Task Points_level_and_history_reflect_the_ledger()
    {
        var (token, id) = await NewLearnerAsync();
        await _factory.Ledger.GiveAsync(id, 30);

        var points = await GetAsync<PointsSummaryResponse>("/api/v1/points/me", token);
        var history = await GetAsync<PointsHistoryResponse>("/api/v1/points/me/history?pageSize=5", token);
        var me = await GetAsync<MeResponse>("/api/v1/me", token);

        Assert.Equal((30, 2, "Sprout"), (points.Points, points.Standing.Level, points.Standing.Title));
        Assert.Equal(30, Assert.Single(history.Entries).Amount);
        Assert.Equal((30, 2), (me.Points, me.Level));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.GetWithTokenAsync("/api/v1/points/me/history?pageSize=500", token)).StatusCode);
    }

    [Fact]
    public async Task Rewards_unlock_with_level_and_claim_once()
    {
        var (token, id) = await NewLearnerAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("/api/v1/rewards/greens-seed-pack/claim", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync("/api/v1/rewards/nope/claim", token)).StatusCode);

        await _factory.Ledger.GiveAsync(id, 25);
        var first = (await (await PostAsync("/api/v1/rewards/greens-seed-pack/claim", token)).Content.ReadFromJsonAsync<ClaimRewardResponse>())!;
        var again = (await (await PostAsync("/api/v1/rewards/greens-seed-pack/claim", token)).Content.ReadFromJsonAsync<ClaimRewardResponse>())!;
        var rewards = await GetAsync<List<RewardResponse>>("/api/v1/rewards", token);

        Assert.Equal(2, first.Items.Count);
        Assert.True(again.IsReplay);
        Assert.Empty(again.Items);
        Assert.Equal("Claimed", rewards.Single(r => r.Code == "greens-seed-pack").Status);
        Assert.Equal("Available", rewards.Single(r => r.Code == "scarecrow").Status);
        Assert.Equal("Locked", rewards.Single(r => r.Code == "farm-trophy").Status);
    }

    [Fact]
    public async Task Tomatoes_and_the_harvest_activity_wait_for_level_two()
    {
        var (token, id) = await NewLearnerAsync();
        var farm = (await (await PostAsync("/api/v1/farms", token)).Content.ReadFromJsonAsync<FarmResponse>())!;
        var plot = farm.Plots.First(p => p.Status == "Empty").Id;

        var lockedPlant = await PostAsync("/api/v1/crops/plant", token, new { plotId = plot, cropCode = "tomato" });
        var lockedActivity = await PostAsync("/api/v1/activities/crop-harvest/attempts", token);

        await _factory.Ledger.GiveAsync(id, 25);
        await PostAsync("/api/v1/rewards/tomato-seed-pack/claim", token);
        var planted = await PostAsync("/api/v1/crops/plant", token, new { plotId = plot, cropCode = "tomato" });
        var started = await PostAsync("/api/v1/activities/crop-harvest/attempts", token);

        Assert.Equal(HttpStatusCode.Conflict, lockedPlant.StatusCode);
        Assert.Contains("level 2", await lockedPlant.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, lockedActivity.StatusCode);
        Assert.Equal(HttpStatusCode.OK, planted.StatusCode);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
    }

    [Fact]
    public async Task Teachers_see_levels_but_not_learner_points()
    {
        var teacher = await _client.SignUpTeacherAsync();

        Assert.Equal(HttpStatusCode.OK, (await _client.GetWithTokenAsync("/api/v1/levels", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetWithTokenAsync("/api/v1/points/me", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync("/api/v1/rewards/farm-sign/claim", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetWithTokenAsync("/api/v1/levels", null)).StatusCode);
    }
}
