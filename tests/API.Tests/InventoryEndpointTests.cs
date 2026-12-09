using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Features.Crops.DTOs;
using Application.Features.Farms.DTOs;
using Application.Features.Inventory.DTOs;

namespace API.Tests;

public class InventoryEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public InventoryEndpointTests(ApiFactory factory) => _client = factory.CreateClient();

    private Task<HttpResponseMessage> PostAsync(string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body is not null) request.Content = JsonContent.Create(body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private async Task<InventoryResponse> InventoryAsync(string token) =>
        (await (await _client.GetWithTokenAsync("/api/v1/inventory", token)).Content.ReadFromJsonAsync<InventoryResponse>())!;

    [Fact]
    public async Task Learner_starts_with_a_kit_and_planting_uses_a_seed()
    {
        var teacher = await _client.SignUpTeacherAsync();
        var section = await _client.CreateSectionAsync(teacher.AccessToken);
        var learner = await _client.SignUpLearnerAsync(section.JoinCode);
        var farm = (await (await PostAsync("/api/v1/farms", learner.AccessToken)).Content.ReadFromJsonAsync<FarmResponse>())!;

        var before = await InventoryAsync(learner.AccessToken);
        var planted = (await (await PostAsync("/api/v1/crops/plant", learner.AccessToken,
            new { plotId = farm.Plots.First(p => p.Status == "Empty").Id, cropCode = "lettuce" }))
            .Content.ReadFromJsonAsync<PlantCropResponse>())!;
        var after = await InventoryAsync(learner.AccessToken);

        int Seeds(InventoryResponse i) => i.Items.Single(x => x.Code == "seed-lettuce").Quantity;
        Assert.Equal(3, Seeds(before));
        Assert.Equal(new ItemChangeResponse("seed-lettuce", "Lettuce seeds", -1, 0, 2), Assert.Single(planted.Items));
        Assert.Equal(2, Seeds(after));
    }

    [Fact]
    public async Task Inventory_is_for_learners_and_the_catalog_for_everyone()
    {
        var teacher = await _client.SignUpTeacherAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetWithTokenAsync("/api/v1/inventory", teacher.AccessToken)).StatusCode);
        var catalog = await _client.GetWithTokenAsync("/api/v1/inventory/catalog", teacher.AccessToken);
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        Assert.Contains((await catalog.Content.ReadFromJsonAsync<List<ItemDefinitionResponse>>())!, i => i.Code == "egg");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetWithTokenAsync("/api/v1/inventory", null)).StatusCode);
    }
}
