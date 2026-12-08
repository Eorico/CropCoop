using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Farms.DTOs;
using Application.Features.Identity.DTOs;
using Domain.Identity.ValueObjects;

namespace API.Tests;

public class FarmEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public FarmEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<AuthResponse> NewLearnerAsync()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        return await _client.SignUpLearnerAsync(section.JoinCode);
    }

    private Task<HttpResponseMessage> PostAsync(string url, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Learner_creates_then_reads_their_farm()
    {
        var learner = await NewLearnerAsync();

        var before = await _client.GetWithTokenAsync("/api/v1/farms/me", learner.AccessToken);
        var created = await PostAsync("/api/v1/farms", learner.AccessToken);
        var duplicate = await PostAsync("/api/v1/farms", learner.AccessToken);
        var after = await _client.GetWithTokenAsync("/api/v1/farms/me", learner.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, before.StatusCode);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var farm = (await after.Content.ReadFromJsonAsync<FarmResponse>())!;
        Assert.Equal((await created.Content.ReadFromJsonAsync<FarmResponse>())!.Id, farm.Id);
        Assert.Equal(9, farm.Plots.Count);
    }

    [Fact]
    public async Task Teachers_get_403_and_anonymous_callers_get_401()
    {
        var teacher = await _client.SignUpTeacherAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync("/api/v1/farms", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetWithTokenAsync("/api/v1/farms/me", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync("/api/v1/farms", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetWithTokenAsync("/api/v1/farms/me", null)).StatusCode);
    }

    [Fact]
    public async Task Unlock_needs_points_and_the_result_persists()
    {
        var learner = await NewLearnerAsync();
        var farm = (await (await PostAsync("/api/v1/farms", learner.AccessToken)).Content.ReadFromJsonAsync<FarmResponse>())!;
        var locked = farm.Plots.First(p => p.Status == "Locked");
        var url = $"/api/v1/farms/me/plots/{locked.Id}/unlock";

        var tooPoor = await PostAsync(url, learner.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, tooPoor.StatusCode);
        Assert.Contains("Farm.NotEnoughPoints", await tooPoor.Content.ReadAsStringAsync());

        _factory.Learners.Items.Single(l => l.Id == new LearnerId(learner.User.Id)).AwardPoints(locked.UnlockCost);

        var unlocked = await PostAsync(url, learner.AccessToken);
        var twice = await PostAsync(url, learner.AccessToken);
        var reread = (await (await _client.GetWithTokenAsync("/api/v1/farms/me", learner.AccessToken))
            .Content.ReadFromJsonAsync<FarmResponse>())!;

        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("Empty", reread.Plots.Single(p => p.Id == locked.Id).Status);
    }

    [Fact]
    public async Task Unknown_plot_is_404_and_a_bad_id_is_not_routed()
    {
        var learner = await NewLearnerAsync();
        await PostAsync("/api/v1/farms", learner.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync($"/api/v1/farms/me/plots/{Guid.NewGuid()}/unlock", learner.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await PostAsync("/api/v1/farms/me/plots/not-a-guid/unlock", learner.AccessToken)).StatusCode);
    }
}
