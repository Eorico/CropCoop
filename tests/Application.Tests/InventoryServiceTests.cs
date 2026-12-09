using Application.Features.Inventory.Common;
using Domain.Identity.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class InventoryServiceTests
{
    private readonly InMemoryInventoryRepository _repo = new();
    private readonly InventoryService _service;
    private readonly LearnerId _learner = LearnerId.New();

    public InventoryServiceTests() => _service = new InventoryService(_repo, new TestItemCatalog(), new ManualClock());

    private async Task<int> Have(string code) => (await _service.GetOrCreateAsync(_learner, default)).QuantityOf(code);

    [Fact]
    public async Task First_use_creates_the_inventory_with_the_starter_kit_once()
    {
        var a = await _service.GetOrCreateAsync(_learner, default);
        var b = await _service.GetOrCreateAsync(_learner, default);

        Assert.Equal(5, a.QuantityOf("seed-pechay"));
        Assert.Equal(2, b.QuantityOf("fertilizer"));
        Assert.Equal(1, b.Version);
    }

    [Fact]
    public async Task Retrying_an_operation_is_a_replay()
    {
        var first = await _service.ApplyAsync(_learner, "crop:7:harvest", new[] { ("produce-pechay", 6) }, default);
        var retry = await _service.ApplyAsync(_learner, "crop:7:harvest", new[] { ("produce-pechay", 6) }, default);

        Assert.False(first.Value.IsReplay);
        Assert.True(retry.Value.IsReplay);
        Assert.Empty(retry.Value.Changes);
        Assert.Equal(6, await Have("produce-pechay"));
    }

    [Fact]
    public async Task Unknown_items_and_shortages_are_errors_that_change_nothing()
    {
        Assert.Equal("Inventory.UnknownItem",
            (await _service.ApplyAsync(_learner, "x", new[] { ("gold", 1) }, default)).Error.Code);

        var shortage = await _service.ApplyAsync(_learner, "y", new[] { ("seed-pechay", -9) }, default);
        Assert.Equal("Inventory.InsufficientItems", shortage.Error.Code);
        Assert.Contains("need 9 Pechay seeds; you have 5", shortage.Error.Message);
        Assert.Equal(5, await Have("seed-pechay"));
    }

    [Fact]
    public async Task Capacity_caps_gains()
    {
        var result = await _service.ApplyAsync(_learner, "eggs", new[] { ("tiny", 5) }, default);

        var change = Assert.Single(result.Value.Changes);
        Assert.Equal((3, 2), (change.Applied, change.Overflow));
        Assert.Equal(3, await Have("tiny"));
    }

    [Fact]
    public async Task Many_parallel_changes_all_land_exactly_once()
    {
        await _service.GetOrCreateAsync(_learner, default);

        // 5 different uses at once, plus a duplicate of each: the retries resolve the version races.
        var ops = Enumerable.Range(0, 5).SelectMany(i => new[] { $"use-{i}", $"use-{i}" });
        var results = await Task.WhenAll(ops.Select(op => Task.Run(() =>
            _service.ApplyAsync(_learner, op, new[] { ("seed-pechay", -1) }, default))));

        Assert.All(results, r => Assert.True(r.IsSuccess || r.Error.Code is not null));
        Assert.Equal(0, await Have("seed-pechay"));
        Assert.Equal(5, results.Count(r => r.IsSuccess && !r.Value.IsReplay));
    }
}
