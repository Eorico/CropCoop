using Application.Abstractions.Persistence;
using Application.Features.Crops.Commands.FertilizeCrop;
using Application.Features.Crops.Commands.HarvestCrop;
using Application.Features.Crops.Commands.PlantCrop;
using Application.Features.Crops.Commands.WaterCrop;
using Application.Features.Crops.Common;
using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Crops.Queries.GetCrop;
using Application.Features.Crops.Queries.GetMyCrops;
using Domain.Common;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Farms.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class CropHandlerTests
{
    private readonly InMemoryFarmRepository _farms = new();
    private readonly InMemoryCropRepository _crops = new();
    private readonly TestCropCatalog _catalog = new();
    private readonly FixedWeather _weather = new();
    private readonly ManualClock _clock = new();
    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly InMemoryInventoryRepository _inventories = new();
    private InventoryService Inventory => new(_inventories, new TestItemCatalog(), _clock);
    private ProgressionService Progression => new(_ledger, new TestProgressionCatalog());
    private readonly LearnerId _learnerId = LearnerId.New();
    private readonly Farm _farm;

    public CropHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        _farm = Farm.Create(_learnerId, FarmLayout.Starter, _clock.GetUtcNow().UtcDateTime);
        _farms.AddAsync(_farm, default).GetAwaiter().GetResult();
    }

    private FakeCurrentUser User(LearnerId? id = null) =>
        new() { IsAuthenticated = true, Role = "Learner", UserId = (id ?? _learnerId).Value };

    private CropAccess Access(LearnerId? id = null) => new(_crops, _catalog, User(id));
    private Guid EmptyPlot => _farm.Plots.First(p => p.Status == PlotStatus.Empty).Id.Value;
    private Guid LockedPlot => _farm.Plots.First(p => p.Status == PlotStatus.Locked).Id.Value;
    private void Hours(double h) => _clock.Advance(TimeSpan.FromHours(h));

    private Task<Result<Features.Crops.DTOs.PlantCropResponse>> PlantFull(Guid plotId, string code = "pechay") =>
        new PlantCropCommandHandler(_farms, _crops, _catalog, Inventory, Progression, _weather, User(), _clock)
            .Handle(new PlantCropCommand(plotId, code), default);

    private async Task<Result<Features.Crops.DTOs.CropResponse>> Plant(Guid plotId, string code = "pechay")
    {
        var result = await PlantFull(plotId, code);
        return result.IsSuccess ? result.Value.Crop : result.Error;
    }

    private async Task<int> Have(string item) => (await Inventory.GetOrCreateAsync(_learnerId, default)).QuantityOf(item);

    private Task<Result<Features.Crops.DTOs.CareResponse>> Water(Guid cropId, LearnerId? who = null) =>
        new WaterCropCommandHandler(Access(who), _crops, _weather, _ledger, _clock).Handle(new WaterCropCommand(cropId), default);

    private Task<Result<Features.Crops.DTOs.HarvestResponse>> Harvest(Guid cropId) =>
        new HarvestCropCommandHandler(Access(), _crops, _farms, _weather, _ledger, Inventory, _clock).Handle(new HarvestCropCommand(cropId), default);

    private async Task<PlotStatus> PlotStatusOf(Guid plotId) =>
        (await _farms.GetByOwnerAsync(_learnerId, default))!.FindPlot(new PlotId(plotId))!.Status;

    [Fact]
    public async Task Planting_on_an_empty_plot_occupies_it()
    {
        var plot = EmptyPlot;

        var result = await Plant(plot);

        Assert.True(result.IsSuccess);
        Assert.Equal("Seed", result.Value.Stage);
        Assert.Equal("Wet", result.Value.Moisture);
        Assert.Equal(PlotStatus.Occupied, await PlotStatusOf(plot));
        var farm = (await _farms.GetByOwnerAsync(_learnerId, default))!;
        Assert.Equal(result.Value.Id, farm.FindPlot(new PlotId(plot))!.OccupantId);
    }

    [Fact]
    public async Task Planting_is_refused_on_locked_or_occupied_plots_and_for_unknown_crops()
    {
        var plot = EmptyPlot;
        await Plant(plot);

        Assert.Equal("Crop.PlotLocked", (await Plant(LockedPlot)).Error.Code);
        Assert.Equal("Crop.PlotOccupied", (await Plant(plot)).Error.Code);
        Assert.Equal("Crop.UnknownType", (await Plant(EmptyPlot, "durian")).Error.Code);
        Assert.Equal(ErrorType.NotFound, (await Plant(Guid.NewGuid())).Error.Type);
        Assert.Equal(1, _crops.Count);
    }

    [Fact]
    public async Task Planting_without_a_farm_is_404()
    {
        var stranger = LearnerId.New();
        var result = await new PlantCropCommandHandler(_farms, _crops, _catalog, Inventory, Progression, _weather, User(stranger), _clock)
            .Handle(new PlantCropCommand(EmptyPlot, "pechay"), default);
        Assert.Equal("Farm.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task If_saving_the_crop_fails_the_plot_is_given_back()
    {
        var plot = EmptyPlot;
        // A stray growing crop already sits on the plot in the crop store (the farm doesn't know).
        await _crops.AddAsync(Crop.Plant(_learnerId, _farm.Id, new PlotId(plot), TestCropCatalog.Pechay, DateTime.UtcNow), default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => Plant(plot));

        Assert.Equal(PlotStatus.Empty, await PlotStatusOf(plot));
        Assert.Equal(5, await Have("seed-pechay"));   // the seed came back
    }

    [Fact]
    public async Task Care_is_judged_by_the_server_with_feedback()
    {
        var crop = (await Plant(EmptyPlot)).Value;

        var tooSoon = await Water(crop.Id);
        Hours(13);
        var right = await Water(crop.Id);

        Assert.False(tooSoon.Value.IsCorrect);
        Assert.Equal("Overwatered", tooSoon.Value.Verdict);
        Assert.Contains("wet", tooSoon.Value.Feedback);
        Assert.True(right.Value.IsCorrect);
        Assert.Equal("WateredDrySoil", right.Value.Verdict);
        Assert.Equal(1, right.Value.Crop.Mistakes);
    }

    [Fact]
    public async Task Rain_changes_which_decision_is_correct()
    {
        var crop = (await Plant(EmptyPlot)).Value;
        Hours(20);
        _weather.Reading = new WeatherReading(Weather.Rainy, _clock.GetUtcNow().UtcDateTime);

        var result = await Water(crop.Id);

        Assert.Equal("WateredInRain", result.Value.Verdict);
        Assert.False(result.Value.IsCorrect);
    }

    [Fact]
    public async Task Fertilizing_a_seed_is_wrong()
    {
        var crop = (await Plant(EmptyPlot)).Value;
        var result = await new FertilizeCropCommandHandler(Access(), _crops, Inventory, _weather, _ledger, _clock)
            .Handle(new FertilizeCropCommand(crop.Id), default);
        Assert.Equal("FertilizedSeed", result.Value.Verdict);
    }

    [Fact]
    public async Task No_early_harvest_then_one_harvest_that_frees_the_plot()
    {
        var plot = EmptyPlot;
        var crop = (await Plant(plot)).Value;

        Hours(71);
        var early = await Harvest(crop.Id);
        Hours(1);
        var harvest = await Harvest(crop.Id);
        var again = await Harvest(crop.Id);

        Assert.Equal("Crop.NotMature", early.Error.Code);
        Assert.Equal(6 - 1, harvest.Value.Quantity);   // wilting at harvest: never watered after planting
        Assert.Equal("heads", harvest.Value.Unit);
        Assert.Equal(ErrorType.Conflict, again.Error.Type);
        Assert.Equal(PlotStatus.Empty, await PlotStatusOf(plot));
        Assert.Empty(await new GetMyCropsQueryHandler(_crops, _catalog, _weather, User(), _clock)
            .Handle(new GetMyCropsQuery(), default));
    }

    [Fact]
    public async Task Another_learners_crop_looks_like_not_found()
    {
        var crop = (await Plant(EmptyPlot)).Value;
        var other = LearnerId.New();

        Assert.Equal("Crop.NotFound", (await Water(crop.Id, other)).Error.Code);
        Assert.Equal("Crop.NotFound", (await new GetCropQueryHandler(Access(other), _weather, _clock)
            .Handle(new GetCropQuery(crop.Id), default)).Error.Code);
    }

    [Fact]
    public async Task Two_parallel_changes_to_one_crop_conflict()
    {
        var crop = (await Plant(EmptyPlot)).Value;
        var a = (await _crops.GetByIdAsync(new CropId(crop.Id), default))!;
        var b = (await _crops.GetByIdAsync(new CropId(crop.Id), default))!;
        var now = _clock.GetUtcNow().UtcDateTime.AddHours(80);

        a.Harvest(now, TestCropCatalog.Pechay, _weather.Reading);
        await _crops.UpdateAsync(a, default);
        b.Harvest(now, TestCropCatalog.Pechay, _weather.Reading);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _crops.UpdateAsync(b, default));
    }

    [Fact]
    public async Task Two_plantings_racing_for_one_plot_only_one_wins()
    {
        var plot = new PlotId(EmptyPlot);
        var a = (await _farms.GetByOwnerAsync(_learnerId, default))!;
        var b = (await _farms.GetByOwnerAsync(_learnerId, default))!;

        a.OccupyPlot(plot, Guid.NewGuid());
        await _farms.UpdateAsync(a, default);
        b.OccupyPlot(plot, Guid.NewGuid());

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _farms.UpdateAsync(b, default));
    }

    [Fact]
    public async Task Correct_care_and_harvest_earn_points_once()
    {
        var crop = (await Plant(EmptyPlot)).Value;

        var wrong = await Water(crop.Id);          // soil still wet
        Hours(13);
        var right = await Water(crop.Id);
        Hours(60);
        var harvest = await Harvest(crop.Id);
        await Harvest(crop.Id);                    // second harvest: refused, nothing paid

        Assert.Equal(0, wrong.Value.PointsAwarded);
        Assert.Equal(Features.Crops.Common.CropPoints.CorrectCare, right.Value.PointsAwarded);
        Assert.Equal(Features.Crops.Common.CropPoints.Harvest, harvest.Value.PointsAwarded);
        Assert.Equal(Features.Crops.Common.CropPoints.CorrectCare + Features.Crops.Common.CropPoints.Harvest,
            _ledger.TotalFor(_learnerId));
    }

    private Task<Result<Features.Crops.DTOs.CareResponse>> Fertilize(Guid cropId) =>
        new FertilizeCropCommandHandler(Access(), _crops, Inventory, _weather, _ledger, _clock)
            .Handle(new FertilizeCropCommand(cropId), default);

    [Fact]
    public async Task Planting_uses_a_seed_and_fails_cleanly_without_one()
    {
        var plots = _farm.Plots.Where(p => p.Status == PlotStatus.Empty).Select(p => p.Id.Value).ToList();

        var planted = (await PlantFull(plots[0])).Value;
        Assert.Equal(-1, Assert.Single(planted.Items).Change);
        Assert.Equal(4, await Have("seed-pechay"));

        await Inventory.ApplyAsync(_learnerId, "test:use-seeds", new[] { ("seed-pechay", -4) }, default);
        var refused = await Plant(plots[1]);

        Assert.Equal("Inventory.InsufficientItems", refused.Error.Code);
        Assert.Equal(PlotStatus.Empty, await PlotStatusOf(plots[1]));   // no plot claimed
        Assert.Equal(1, _crops.Count);
    }

    [Fact]
    public async Task Fertilizing_uses_fertilizer_right_or_wrong_and_stops_when_out()
    {
        var crop = (await Plant(EmptyPlot)).Value;

        var first = await Fertilize(crop.Id);      // a seed: wrong, but fertilizer is used
        var second = await Fertilize(crop.Id);
        var third = await Fertilize(crop.Id);

        Assert.False(first.Value.IsCorrect);
        Assert.Equal(-1, Assert.Single(first.Value.Items).Change);
        Assert.True(second.IsSuccess);
        Assert.Equal("Inventory.InsufficientItems", third.Error.Code);
        Assert.Equal(0, await Have("fertilizer"));
        Assert.Equal(2, (await _crops.GetByIdAsync(new CropId(crop.Id), default))!.CareLog.Count);
    }

    [Fact]
    public async Task Harvest_stores_the_produce_and_returns_seeds_once()
    {
        var crop = (await Plant(EmptyPlot)).Value;
        Hours(13);
        await Water(crop.Id);
        Hours(60);

        var harvest = (await Harvest(crop.Id)).Value;
        await Harvest(crop.Id);                     // refused: no second delivery

        Assert.Equal(harvest.Quantity, await Have("produce-pechay"));
        Assert.Equal(4 + TestCropCatalog.Pechay.SeedsReturnedOnHarvest, await Have("seed-pechay"));
        Assert.Contains(harvest.Items, i => i.Code == "produce-pechay" && i.Change == harvest.Quantity);
    }

    [Fact]
    public async Task Parallel_plantings_on_different_plots_all_succeed_but_one_plot_takes_one_crop()
    {
        var plots = _farm.Plots.Where(p => p.Status == PlotStatus.Empty).Select(p => p.Id.Value).ToList();

        var results = await Task.WhenAll(plots.Concat(new[] { plots[0] }).Select(p => Task.Run(() => Plant(p))));

        Assert.Equal(3, results.Count(r => r.IsSuccess));
        Assert.Equal("Crop.PlotOccupied", Assert.Single(results, r => r.IsFailure).Error.Code);
        Assert.Equal(5 - 3, await Have("seed-pechay"));
        Assert.All(plots, p => Assert.Equal(PlotStatus.Occupied, PlotStatusOf(p).Result));
    }
}
