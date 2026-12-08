using Domain.Common;
using Domain.Farms.Entities;
using Domain.Farms.Events;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

public class FarmTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);

    private static Farm NewFarm() => Farm.Create(LearnerId.New(), FarmLayout.Starter, Now);
    private static LandPlot FirstLocked(Farm f) => f.Plots.First(p => p.Status == PlotStatus.Locked);
    private static LandPlot FirstEmpty(Farm f) => f.Plots.First(p => p.Status == PlotStatus.Empty);

    [Fact]
    public void Starter_farm_is_3x3_with_free_plots_open_and_the_rest_locked()
    {
        var farm = NewFarm();

        Assert.Equal(3, farm.Rows);
        Assert.Equal(3, farm.Columns);
        Assert.Equal(9, farm.Plots.Count);
        Assert.Equal(3, farm.Plots.Count(p => p.Status == PlotStatus.Empty));
        Assert.All(farm.Plots.Where(p => p.UnlockCost > 0), p => Assert.Equal(PlotStatus.Locked, p.Status));
        Assert.Equal(9, farm.Plots.Select(p => (p.Row, p.Column)).Distinct().Count());
        Assert.IsType<FarmCreated>(Assert.Single(farm.DomainEvents));
    }

    [Fact]
    public void Farm_needs_an_owner()
    {
        Assert.Throws<DomainException>(() => Farm.Create(new LearnerId(Guid.Empty), FarmLayout.Starter, Now));
    }

    [Fact]
    public void Unlock_needs_enough_points()
    {
        var farm = NewFarm();
        var plot = FirstLocked(farm);

        Assert.Throws<DomainException>(() => farm.UnlockPlot(plot.Id, plot.UnlockCost - 1, Now));
        Assert.Equal(PlotStatus.Locked, plot.Status);
    }

    [Fact]
    public void Unlock_opens_the_plot_and_raises_an_event()
    {
        var farm = NewFarm();
        var plot = FirstLocked(farm);
        farm.ClearDomainEvents();

        farm.UnlockPlot(plot.Id, plot.UnlockCost, Now);

        Assert.Equal(PlotStatus.Empty, plot.Status);
        Assert.Equal(Now, plot.UnlockedAtUtc);
        Assert.IsType<PlotUnlocked>(Assert.Single(farm.DomainEvents));
    }

    [Fact]
    public void A_plot_cannot_be_unlocked_twice()
    {
        var farm = NewFarm();
        var plot = FirstLocked(farm);
        farm.UnlockPlot(plot.Id, 1000, Now);

        Assert.Throws<DomainException>(() => farm.UnlockPlot(plot.Id, 1000, Now));
    }

    [Fact]
    public void Unknown_plot_is_rejected()
    {
        Assert.Throws<DomainException>(() => NewFarm().UnlockPlot(PlotId.New(), 1000, Now));
    }

    [Fact]
    public void A_locked_plot_cannot_be_occupied()
    {
        var farm = NewFarm();
        Assert.Throws<DomainException>(() => farm.OccupyPlot(FirstLocked(farm).Id, Guid.NewGuid()));
    }

    [Fact]
    public void An_occupied_plot_cannot_be_occupied_again_until_released()
    {
        var farm = NewFarm();
        var plot = FirstEmpty(farm);
        var crop = Guid.NewGuid();

        farm.OccupyPlot(plot.Id, crop);
        Assert.Equal(PlotStatus.Occupied, plot.Status);
        Assert.Throws<DomainException>(() => farm.OccupyPlot(plot.Id, Guid.NewGuid()));
        Assert.Throws<DomainException>(() => farm.ReleasePlot(plot.Id, Guid.NewGuid()));

        farm.ReleasePlot(plot.Id, crop);
        Assert.Equal(PlotStatus.Empty, plot.Status);
        Assert.Null(plot.OccupantId);
    }
}
