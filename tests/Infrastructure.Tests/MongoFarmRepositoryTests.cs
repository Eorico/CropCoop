using Application.Abstractions.Persistence;
using Domain.Farms.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoFarmRepositoryTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoFarmRepositoryTests(MongoFixture mongo) => _mongo = mongo;

    [MongoFact]
    public async Task Farm_round_trips_with_all_plots()
    {
        var repo = new FarmRepository(_mongo.Context);
        var farm = Farm.Create(LearnerId.New(), FarmLayout.Starter, Now);
        farm.OccupyPlot(farm.Plots.First(p => p.Status == PlotStatus.Empty).Id, Guid.NewGuid());

        await repo.AddAsync(farm, default);
        var loaded = await repo.GetByOwnerAsync(farm.OwnerId, default);

        Assert.NotNull(loaded);
        Assert.Equal(farm.Id, loaded.Id);
        Assert.Equal(1, loaded.Version);
        Assert.Equal(9, loaded.Plots.Count);
        foreach (var plot in farm.Plots)
        {
            var other = loaded.FindPlot(plot.Id)!;
            Assert.Equal((plot.Row, plot.Column, plot.Status, plot.UnlockCost, plot.OccupantId),
                (other.Row, other.Column, other.Status, other.UnlockCost, other.OccupantId));
        }
    }

    [MongoFact]
    public async Task Only_one_farm_per_learner()
    {
        var repo = new FarmRepository(_mongo.Context);
        var owner = LearnerId.New();
        await repo.AddAsync(Farm.Create(owner, FarmLayout.Starter, Now), default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => repo.AddAsync(Farm.Create(owner, FarmLayout.Starter, Now), default));
    }

    [MongoFact]
    public async Task Update_bumps_the_version_and_rejects_a_stale_copy()
    {
        var repo = new FarmRepository(_mongo.Context);
        var farm = Farm.Create(LearnerId.New(), FarmLayout.Starter, Now);
        await repo.AddAsync(farm, default);

        var a = (await repo.GetByOwnerAsync(farm.OwnerId, default))!;
        var b = (await repo.GetByOwnerAsync(farm.OwnerId, default))!;
        var plotId = a.Plots.First(p => p.Status == PlotStatus.Locked).Id;

        a.UnlockPlot(plotId, 1000, Now);
        await repo.UpdateAsync(a, default);
        b.UnlockPlot(plotId, 1000, Now);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
        var saved = (await repo.GetByOwnerAsync(farm.OwnerId, default))!;
        Assert.Equal(2, saved.Version);
        Assert.Equal(PlotStatus.Empty, saved.FindPlot(plotId)!.Status);
        Assert.Equal(Now, saved.FindPlot(plotId)!.UnlockedAtUtc);
    }
}
