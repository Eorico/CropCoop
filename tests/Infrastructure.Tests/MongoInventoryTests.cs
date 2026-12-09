using Application.Abstractions.Persistence;
using Application.Features.Inventory.Common;
using Domain.Identity.ValueObjects;
using Domain.Inventory.Entities;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoInventoryTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoInventoryTests(MongoFixture mongo) => _mongo = mongo;

    [MongoFact]
    public async Task Inventory_round_trips_and_one_per_learner()
    {
        var repo = new InventoryRepository(_mongo.Context);
        var inventory = LearnerInventory.Create(LearnerId.New(), new StaticItemCatalog().All, Now);

        await repo.AddAsync(inventory, default);
        var loaded = (await repo.GetAsync(inventory.Id, default))!;

        Assert.Equal(inventory.Holdings, loaded.Holdings);
        Assert.Equal(inventory.RecentOperations, loaded.RecentOperations);
        Assert.Equal(1, loaded.Version);
        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => repo.AddAsync(inventory, default));
    }

    [MongoFact]
    public async Task Stale_copies_conflict()
    {
        var repo = new InventoryRepository(_mongo.Context);
        var catalog = new StaticItemCatalog();
        var inventory = LearnerInventory.Create(LearnerId.New(), catalog.All, Now);
        await repo.AddAsync(inventory, default);
        var a = (await repo.GetAsync(inventory.Id, default))!;
        var b = (await repo.GetAsync(inventory.Id, default))!;
        var seed = catalog.Find("seed-pechay")!;

        a.Apply("a", new[] { new Domain.Inventory.ValueObjects.ItemDelta(seed, -1) }, Now);
        await repo.UpdateAsync(a, default);
        b.Apply("b", new[] { new Domain.Inventory.ValueObjects.ItemDelta(seed, -1) }, Now);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
    }

    [MongoFact]
    public async Task Parallel_uses_through_the_service_never_overspend()
    {
        var service = new InventoryService(new InventoryRepository(_mongo.Context), new StaticItemCatalog(), TimeProvider.System);
        var learner = LearnerId.New();
        await service.GetOrCreateAsync(learner, default);   // 5 pechay seeds

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
            service.ApplyAsync(learner, $"use-{i}", new[] { ("seed-pechay", -1) }, default)));

        var left = (await service.GetOrCreateAsync(learner, default)).QuantityOf("seed-pechay");
        Assert.Equal(0, left);
        Assert.Equal(5, results.Count(r => r.IsSuccess));   // each success took exactly one seed
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Equal("Inventory.InsufficientItems", r.Error.Code));
    }
}

public class ItemCatalogTests
{
    [Fact]
    public void Every_crop_has_its_seed_and_produce_in_the_item_catalog()
    {
        var items = new StaticItemCatalog();
        Assert.All(new StaticCropCatalog().All, crop =>
        {
            Assert.NotNull(items.Find(crop.SeedItemCode));
            Assert.NotNull(items.Find(crop.ProduceItemCode));
        });
        Assert.NotNull(items.Find("fertilizer"));
    }
}
