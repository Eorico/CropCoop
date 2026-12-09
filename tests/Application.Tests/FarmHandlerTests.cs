using Application.Abstractions.Persistence;
using Application.Features.Farms.Commands.CreateFarm;
using Application.Features.Farms.Commands.UnlockPlot;
using Application.Features.Farms.Queries.GetMyFarm;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class FarmHandlerTests
{
    private readonly InMemoryFarmRepository _farms = new();
    private readonly InMemoryLearnerRepository _learners = new();
    private readonly ManualClock _clock = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly Learner _learner;
    private readonly FakeCurrentUser _user;

    public FarmHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        _learner = Learner.Register("Juan", SectionId.New(), Email.Create("juan@example.com"), "h");
        _learners.Items.Add(_learner);
        _user = new FakeCurrentUser { IsAuthenticated = true, Role = "Learner", UserId = _learner.Id.Value };
    }

    private Task<Result<Features.Farms.DTOs.FarmResponse>> Create() =>
        new CreateFarmCommandHandler(_farms, _user, _clock).Handle(new CreateFarmCommand(), default);

    private Task<Result<Features.Farms.DTOs.FarmResponse>> Unlock(Guid plotId) =>
        new UnlockPlotCommandHandler(_farms, _learners, _ledger, _user, _clock).Handle(new UnlockPlotCommand(plotId), default);

    [Fact]
    public async Task Learner_creates_a_farm_once()
    {
        var first = await Create();
        var second = await Create();

        Assert.True(first.IsSuccess);
        Assert.Equal(9, first.Value.Plots.Count);
        Assert.Equal(ErrorType.Conflict, second.Error.Type);
        Assert.Equal(1, _farms.Count);
    }

    [Fact]
    public async Task Get_returns_404_before_the_farm_exists()
    {
        var result = await new GetMyFarmQueryHandler(_farms, _user).Handle(new GetMyFarmQuery(), default);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task Unlock_without_enough_points_fails_and_changes_nothing()
    {
        var farm = (await Create()).Value;
        var locked = farm.Plots.First(p => p.Status == "Locked");

        var result = await Unlock(locked.Id);

        Assert.Equal("Farm.NotEnoughPoints", result.Error.Code);
        var reloaded = await new GetMyFarmQueryHandler(_farms, _user).Handle(new GetMyFarmQuery(), default);
        Assert.Equal("Locked", reloaded.Value.Plots.Single(p => p.Id == locked.Id).Status);
    }

    [Fact]
    public async Task Unlock_succeeds_with_enough_points_and_is_saved()
    {
        var farm = (await Create()).Value;
        var locked = farm.Plots.First(p => p.Status == "Locked");
        await _ledger.GiveAsync(_learner.Id, locked.UnlockCost);

        var result = await Unlock(locked.Id);
        var again = await Unlock(locked.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal("Empty", result.Value.Plots.Single(p => p.Id == locked.Id).Status);
        Assert.Equal(ErrorType.Conflict, again.Error.Type);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, result.Value.Plots.Single(p => p.Id == locked.Id).UnlockedAtUtc);
    }

    [Fact]
    public async Task Unlock_of_an_unknown_plot_is_404()
    {
        await Create();
        Assert.Equal(ErrorType.NotFound, (await Unlock(Guid.NewGuid())).Error.Type);
    }

    [Fact]
    public async Task Saving_a_stale_copy_is_a_concurrency_conflict()
    {
        await Create();
        var a = (await _farms.GetByOwnerAsync(_learner.Id, default))!;
        var b = (await _farms.GetByOwnerAsync(_learner.Id, default))!;
        var plot = a.Plots.First(p => p.Status == Domain.Farms.ValueObjects.PlotStatus.Locked);

        a.UnlockPlot(plot.Id, 1000, DateTime.UtcNow);
        await _farms.UpdateAsync(a, default);
        b.UnlockPlot(plot.Id, 1000, DateTime.UtcNow);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _farms.UpdateAsync(b, default));
    }
}
