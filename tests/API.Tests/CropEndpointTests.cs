using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Crops.DTOs;
using Application.Features.Farms.DTOs;
using Application.Features.Identity.DTOs;

namespace API.Tests;

public class CropEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public CropEndpointTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<(AuthResponse Learner, FarmResponse Farm)> LearnerWithFarmAsync()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);
        var farm = await (await SendAsync(HttpMethod.Post, "/api/v1/farms", learner.AccessToken))
            .Content.ReadFromJsonAsync<FarmResponse>();
        return (learner, farm!);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> PlantAsync(string token, Guid plotId, string code = "pechay") =>
        SendAsync(HttpMethod.Post, "/api/v1/crops/plant", token, new { plotId, cropCode = code });

    [Fact]
    public async Task Catalog_is_for_any_signed_in_user()
    {
        var teacher = await _client.SignUpTeacherAsync();

        var response = await _client.GetWithTokenAsync("/api/v1/crops/catalog", teacher.AccessToken);
        var anonymous = await _client.GetWithTokenAsync("/api/v1/crops/catalog", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains((await response.Content.ReadFromJsonAsync<List<CropDefinitionResponse>>())!, c => c.Code == "pechay");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Learner_plants_inspects_cares_and_cannot_harvest_early()
    {
        var (learner, farm) = await LearnerWithFarmAsync();
        var plot = farm.Plots.First(p => p.Status == "Empty");

        var planted = await PlantAsync(learner.AccessToken, plot.Id);
        var crop = (await planted.Content.ReadFromJsonAsync<PlantCropResponse>())!.Crop;
        var inspect = await _client.GetWithTokenAsync($"/api/v1/crops/{crop.Id}", learner.AccessToken);
        var mine = await _client.GetWithTokenAsync("/api/v1/crops/me", learner.AccessToken);
        var water = await SendAsync(HttpMethod.Post, $"/api/v1/crops/{crop.Id}/water", learner.AccessToken);
        var harvest = await SendAsync(HttpMethod.Post, $"/api/v1/crops/{crop.Id}/harvest", learner.AccessToken);
        var farmNow = await (await _client.GetWithTokenAsync("/api/v1/farms/me", learner.AccessToken))
            .Content.ReadFromJsonAsync<FarmResponse>();

        Assert.Equal(HttpStatusCode.OK, planted.StatusCode);
        Assert.Equal("Seed", crop.Stage);
        Assert.Equal(HttpStatusCode.OK, inspect.StatusCode);
        Assert.Single((await mine.Content.ReadFromJsonAsync<List<CropResponse>>())!);
        var care = (await water.Content.ReadFromJsonAsync<CareResponse>())!;
        Assert.False(care.IsCorrect);                 // just planted = soil is wet
        Assert.False(string.IsNullOrWhiteSpace(care.Feedback));
        Assert.Equal(HttpStatusCode.BadRequest, harvest.StatusCode);
        Assert.Contains("Crop.NotMature", await harvest.Content.ReadAsStringAsync());
        Assert.Equal("Occupied", farmNow!.Plots.Single(p => p.Id == plot.Id).Status);
    }

    [Fact]
    public async Task Occupied_and_locked_plots_are_409()
    {
        var (learner, farm) = await LearnerWithFarmAsync();
        var empty = farm.Plots.First(p => p.Status == "Empty");
        var locked = farm.Plots.First(p => p.Status == "Locked");

        await PlantAsync(learner.AccessToken, empty.Id);

        Assert.Equal(HttpStatusCode.Conflict, (await PlantAsync(learner.AccessToken, empty.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PlantAsync(learner.AccessToken, locked.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PlantAsync(learner.AccessToken, empty.Id, "durian")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PlantAsync(learner.AccessToken, Guid.Empty)).StatusCode);
    }

    [Fact]
    public async Task Teachers_cannot_plant_and_learners_cannot_touch_each_others_crops()
    {
        var (ana, farm) = await LearnerWithFarmAsync();
        var (ben, _) = await LearnerWithFarmAsync();
        var teacher = await _client.SignUpTeacherAsync();
        var crop = (await (await PlantAsync(ana.AccessToken, farm.Plots.First(p => p.Status == "Empty").Id))
            .Content.ReadFromJsonAsync<PlantCropResponse>())!.Crop;

        Assert.Equal(HttpStatusCode.Forbidden, (await PlantAsync(teacher.AccessToken, Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetWithTokenAsync($"/api/v1/crops/{crop.Id}", ben.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Post, $"/api/v1/crops/{crop.Id}/water", ben.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, $"/api/v1/crops/{crop.Id}/harvest", null)).StatusCode);
    }
}
