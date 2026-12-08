using Domain.Common;
using Domain.Farms.Events;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Farms.Entities;

// A learner's farm: the grid of plots that hosts their learning activities.
// One farm per learner; plots change only through these methods.
public sealed class Farm : AggregateRoot<FarmId>
{
    private readonly List<LandPlot> _plots = new();

    public LearnerId OwnerId { get; private set; }
    public int Rows { get; private set; }
    public int Columns { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public IReadOnlyList<LandPlot> Plots => _plots.AsReadOnly();

    private Farm() { }

    public static Farm Create(LearnerId ownerId, FarmLayout layout, DateTime nowUtc)
    {
        if (ownerId.Value == Guid.Empty) throw new DomainException("A farm needs an owner.");
        if (layout.Rows <= 0 || layout.Columns <= 0) throw new DomainException("Farm layout must have rows and columns.");
        if (layout.UnlockCosts.Count != layout.PlotCount) throw new DomainException("Farm layout needs one unlock cost per plot.");
        if (layout.UnlockCosts.Any(c => c < 0)) throw new DomainException("Unlock costs cannot be negative.");

        var farm = new Farm
        {
            Id = FarmId.New(),
            OwnerId = ownerId,
            Rows = layout.Rows,
            Columns = layout.Columns,
            CreatedAtUtc = nowUtc
        };

        for (var row = 0; row < layout.Rows; row++)
        for (var column = 0; column < layout.Columns; column++)
            farm._plots.Add(LandPlot.Create(row, column, layout.UnlockCosts[row * layout.Columns + column], nowUtc));

        farm.Raise(new FarmCreated(farm.Id, ownerId));
        return farm;
    }

    public static Farm FromPersistence(FarmId id, LearnerId ownerId, int rows, int columns,
        DateTime createdAtUtc, IEnumerable<LandPlot> plots, long version)
    {
        var farm = new Farm
        {
            Id = id,
            OwnerId = ownerId,
            Rows = rows,
            Columns = columns,
            CreatedAtUtc = createdAtUtc
        };
        farm._plots.AddRange(plots);
        farm.RestoreVersion(version);
        return farm;
    }

    public bool IsOwnedBy(Guid learnerId) => OwnerId.Value == learnerId;

    public LandPlot? FindPlot(PlotId plotId) => _plots.FirstOrDefault(p => p.Id == plotId);

    // Unlocking needs the learner's points to reach the plot's cost. Points are a threshold
    // here, not spent (spending arrives with the points ledger in Phase 6).
    public void UnlockPlot(PlotId plotId, int learnerPoints, DateTime nowUtc)
    {
        var plot = RequirePlot(plotId);
        if (learnerPoints < plot.UnlockCost)
            throw new DomainException($"This plot needs {plot.UnlockCost} points to unlock.");

        plot.Unlock(nowUtc);
        Raise(new PlotUnlocked(Id, plotId));
    }

    // Used by crop/poultry activities (Phase 4+): a locked or occupied plot can't be used.
    public void OccupyPlot(PlotId plotId, Guid occupantId) => RequirePlot(plotId).Occupy(occupantId);

    public void ReleasePlot(PlotId plotId, Guid occupantId) => RequirePlot(plotId).Release(occupantId);

    private LandPlot RequirePlot(PlotId plotId) =>
        FindPlot(plotId) ?? throw new DomainException("Plot does not belong to this farm.");
}
