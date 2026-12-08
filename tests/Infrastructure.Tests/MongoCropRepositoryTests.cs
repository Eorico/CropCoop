using Application.Abstractions.Persistence;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Repositories;
using Infrastructure.Simulation;

namespace Infrastructure.Tests;

public class MongoCropRepositoryTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly WeatherReading Sunny = WeatherReading.Clear();
    private static readonly CropDefinition Pechay = new StaticCropCatalog().Find("pechay")!;

    private readonly MongoFixture _mongo;
    public MongoCropRepositoryTests(MongoFixture mongo) => _mongo = mongo;

    private static Crop NewCrop(PlotId? plot = null, LearnerId? owner = null) =>
        Crop.Plant(owner ?? LearnerId.New(), FarmId.New(), plot ?? PlotId.New(), Pechay, Now);

    [MongoFact]
    public async Task Crop_round_trips_with_its_care_log()
    {
        var repo = new CropRepository(_mongo.Context);
        var crop = NewCrop();
        crop.Water(Now.AddHours(1), Pechay, Sunny);
        crop.Fertilize(Now.AddHours(2), Pechay, Sunny);

        await repo.AddAsync(crop, default);
        var loaded = (await repo.GetByIdAsync(crop.Id, default))!;

        Assert.Equal(crop.OwnerId, loaded.OwnerId);
        Assert.Equal(crop.PlotId, loaded.PlotId);
        Assert.Equal("pechay", loaded.CropCode);
        Assert.Equal(crop.LastWateredAtUtc, loaded.LastWateredAtUtc);
        Assert.Equal(crop.LastFertilizedAtUtc, loaded.LastFertilizedAtUtc);
        Assert.Equal(crop.CareLog, loaded.CareLog);
        Assert.Equal(1, loaded.Version);
    }

    [MongoFact]
    public async Task Only_one_growing_crop_per_plot_but_harvested_ones_do_not_block()
    {
        var repo = new CropRepository(_mongo.Context);
        var plot = PlotId.New();
        var first = NewCrop(plot);
        await repo.AddAsync(first, default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => repo.AddAsync(NewCrop(plot), default));

        var loaded = (await repo.GetByIdAsync(first.Id, default))!;
        loaded.Harvest(Now + Pechay.MatureAfter, Pechay, Sunny);
        await repo.UpdateAsync(loaded, default);
        await repo.AddAsync(NewCrop(plot), default);
    }

    [MongoFact]
    public async Task Active_list_skips_harvested_crops_and_other_owners()
    {
        var repo = new CropRepository(_mongo.Context);
        var owner = LearnerId.New();
        var growing = NewCrop(owner: owner);
        var done = NewCrop(owner: owner);
        done.Harvest(Now + Pechay.MatureAfter, Pechay, Sunny);
        await repo.AddAsync(growing, default);
        await repo.AddAsync(done, default);
        await repo.AddAsync(NewCrop(), default);

        var active = await repo.ListActiveByOwnerAsync(owner, default);

        Assert.Equal(growing.Id, Assert.Single(active).Id);
    }

    [MongoFact]
    public async Task A_stale_copy_cannot_overwrite_a_harvest()
    {
        var repo = new CropRepository(_mongo.Context);
        var crop = NewCrop();
        await repo.AddAsync(crop, default);
        var a = (await repo.GetByIdAsync(crop.Id, default))!;
        var b = (await repo.GetByIdAsync(crop.Id, default))!;
        var mature = Now + Pechay.MatureAfter;

        a.Harvest(mature, Pechay, Sunny);
        await repo.UpdateAsync(a, default);
        b.Harvest(mature, Pechay, Sunny);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
    }
}

public class WeatherServiceTests
{
    [Fact]
    public void Weather_is_stable_for_a_day_and_varies_over_a_year()
    {
        var service = new DailyWeatherService();
        var morning = new DateTime(2026, 6, 1, 1, 0, 0, DateTimeKind.Utc);

        Assert.Equal(service.ReadingAt(morning).Today, service.ReadingAt(morning.AddHours(20)).Today);

        var year = Enumerable.Range(0, 365)
            .Select(i => DailyWeatherService.For(DateOnly.FromDateTime(morning).AddDays(i)))
            .GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(4, year.Count);
        Assert.InRange(year[Weather.Rainy], 30, 120);
    }

    [Fact]
    public void After_a_rainy_day_the_last_rain_is_the_end_of_that_day()
    {
        var service = new DailyWeatherService();
        var start = new DateOnly(2026, 6, 1);
        var rainy = Enumerable.Range(0, 60).Select(start.AddDays)
            .First(d => DailyWeatherService.For(d) == Weather.Rainy && DailyWeatherService.For(d.AddDays(1)) != Weather.Rainy);

        var nextNoon = rainy.AddDays(1).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        var reading = service.ReadingAt(nextNoon);

        Assert.Equal(rainy.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), reading.LastRainUtc);
    }
}
