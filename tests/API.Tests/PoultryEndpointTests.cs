using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Identity.DTOs;
using Application.Features.Poultry.DTOs;
using Domain.Identity.ValueObjects;

namespace API.Tests;

public class PoultryEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public PoultryEndpointTests(ApiFactory factory)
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

    private async Task<(string Token, LearnerId Id)> NewLearnerAsync(int points = 0)
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);
        var id = new LearnerId(learner.User.Id);
        if (points > 0) await _factory.Ledger.GiveAsync(id, points);
        return (learner.AccessToken, id);
    }

    [Fact]
    public async Task A_learner_builds_a_coop_gets_a_chick_and_cares_for_it()
    {
        var (token, _) = await NewLearnerAsync(points: 25);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync("/api/v1/poultry/coop", token)).StatusCode);
        var built = await PostAsync("/api/v1/poultry/coop", token);
        var chick = (await (await PostAsync("/api/v1/poultry/chickens", token, new { breedCode = "native", name = "Inahin" }))
            .Content.ReadFromJsonAsync<ChickenResponse>())!;
        var feed = (await (await PostAsync($"/api/v1/poultry/chickens/{chick.Id}/feed", token, new { feedItemCode = "feed-starter" }))
            .Content.ReadFromJsonAsync<PoultryCareResponse>())!;
        var collect = await PostAsync($"/api/v1/poultry/chickens/{chick.Id}/collect", token);
        var coop = (await (await _client.GetWithTokenAsync("/api/v1/poultry/coop", token)).Content.ReadFromJsonAsync<CoopResponse>())!;

        Assert.Equal(HttpStatusCode.OK, built.StatusCode);
        Assert.Equal(("Inahin", "Chick", "feed-starter"), (chick.Name, chick.Stage, chick.RightFeed));
        Assert.Equal("FedTooSoon", feed.Verdict);       // it arrived fed
        Assert.Equal(-1, Assert.Single(feed.Items).Change);
        Assert.Equal(HttpStatusCode.Conflict, collect.StatusCode);
        Assert.Contains("Poultry.NoEggs", await collect.Content.ReadAsStringAsync());
        Assert.Equal(1, coop.Birds);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync($"/api/v1/poultry/chickens/{chick.Id}/feed", token, new { feedItemCode = "" })).StatusCode);
    }

    [Fact]
    public async Task The_coop_waits_for_level_two_and_layers_for_level_three()
    {
        var (token, id) = await NewLearnerAsync();

        var locked = await PostAsync("/api/v1/poultry/coop", token);
        await _factory.Ledger.GiveAsync(id, 25);
        await PostAsync("/api/v1/poultry/coop", token);
        var layer = await PostAsync("/api/v1/poultry/chickens", token, new { breedCode = "layer" });

        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, layer.StatusCode);
        Assert.Contains("level 3", await layer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Birds_are_private_and_teachers_cannot_keep_poultry()
    {
        var (ana, _) = await NewLearnerAsync(points: 25);
        var (ben, _) = await NewLearnerAsync(points: 25);
        await PostAsync("/api/v1/poultry/coop", ana);
        var chick = (await (await PostAsync("/api/v1/poultry/chickens", ana, new { breedCode = "native" }))
            .Content.ReadFromJsonAsync<ChickenResponse>())!;
        var teacher = await _client.SignUpTeacherAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync($"/api/v1/poultry/chickens/{chick.Id}", ben)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/api/v1/poultry/chickens/{chick.Id}/water", ben)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync("/api/v1/poultry/coop", teacher.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetWithTokenAsync("/api/v1/poultry/breeds", teacher.AccessToken)).StatusCode);
    }
}
