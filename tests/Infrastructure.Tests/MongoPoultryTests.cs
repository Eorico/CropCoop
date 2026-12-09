using Application.Abstractions.Persistence;
using Domain.Crops.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoPoultryTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoPoultryTests(MongoFixture mongo) => _mongo = mongo;

    [MongoFact]
    public async Task Coop_round_trips_and_is_one_per_learner()
    {
        var repo = new CoopRepository(_mongo.Context);
        var coop = Coop.Build(LearnerId.New(), Now);
        coop.Admit(Domain.Poultry.ValueObjects.ChickenId.New());
        coop.Clean(Now.AddHours(60));

        await repo.AddAsync(coop, default);
        var loaded = (await repo.GetByOwnerAsync(coop.OwnerId, default))!;

        Assert.Equal(coop.ChickenIds, loaded.ChickenIds);
        Assert.Equal(coop.LastCleanedAtUtc, loaded.LastCleanedAtUtc);
        Assert.Single(loaded.CareLog);
        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => repo.AddAsync(Coop.Build(coop.OwnerId, Now), default));
    }

    [MongoFact]
    public async Task Chicken_round_trips_with_its_lay_time_and_stale_copies_conflict()
    {
        var repo = new ChickenRepository(_mongo.Context);
        var breed = new StaticBreedCatalog().Find("layer")!;
        var hen = Chicken.Acquire(LearnerId.New(), Domain.Poultry.ValueObjects.CoopId.New(), breed, "Hen", Now);
        await repo.AddAsync(hen, default);

        var a = (await repo.GetByIdAsync(hen.Id, default))!;
        var b = (await repo.GetByIdAsync(hen.Id, default))!;
        a.Water(Now.AddHours(50), breed, WeatherReading.Clear());
        await repo.UpdateAsync(a, default);
        b.Water(Now.AddHours(51), breed, WeatherReading.Clear());

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
        var stored = (await repo.GetByIdAsync(hen.Id, default))!;
        Assert.Equal(a.LayBanked, stored.LayBanked);
        Assert.Equal(a.LayAnchorUtc, stored.LayAnchorUtc);
        Assert.Single(await repo.ListByOwnerAsync(hen.OwnerId, default));
    }
}

public class PoultryCatalogTests
{
    [Fact]
    public void Every_breed_feed_exists_and_poultry_activities_cover_the_competencies()
    {
        var items = new StaticItemCatalog();
        Assert.All(new StaticBreedCatalog().All, b =>
        {
            Assert.Equal(Domain.Inventory.ValueObjects.ItemCategory.Feed, items.Find(b.ChickFeedItemCode)!.Category);
            Assert.Equal(Domain.Inventory.ValueObjects.ItemCategory.Feed, items.Find(b.LayerFeedItemCode)!.Category);
        });
        Assert.NotNull(items.Find("egg"));
        Assert.Equal(6, new StaticActivityCatalog().All.Count(a => a.Code.StartsWith("poultry-")));
    }
}
