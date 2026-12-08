using Domain.Common;
using Domain.Farms.ValueObjects;

namespace Domain.Farms.Entities;

// One cell of a farm's grid. Changed only through its Farm (the aggregate root).
public sealed class LandPlot : Entity<PlotId>
{
    public int Row { get; private set; }
    public int Column { get; private set; }
    public PlotStatus Status { get; private set; }
    public int UnlockCost { get; private set; }
    public DateTime? UnlockedAtUtc { get; private set; }

    // What sits on the plot when it is occupied (e.g. a crop id, from Phase 4).
    public Guid? OccupantId { get; private set; }

    public bool IsUnlocked => Status != PlotStatus.Locked;

    private LandPlot() { }

    internal static LandPlot Create(int row, int column, int unlockCost, DateTime nowUtc)
    {
        var startsOpen = unlockCost == 0;
        return new LandPlot
        {
            Id = PlotId.New(),
            Row = row,
            Column = column,
            UnlockCost = unlockCost,
            Status = startsOpen ? PlotStatus.Empty : PlotStatus.Locked,
            UnlockedAtUtc = startsOpen ? nowUtc : null
        };
    }

    public static LandPlot FromPersistence(PlotId id, int row, int column, PlotStatus status,
        int unlockCost, DateTime? unlockedAtUtc, Guid? occupantId) => new()
    {
        Id = id,
        Row = row,
        Column = column,
        Status = status,
        UnlockCost = unlockCost,
        UnlockedAtUtc = unlockedAtUtc,
        OccupantId = occupantId
    };

    internal void Unlock(DateTime nowUtc)
    {
        if (IsUnlocked) throw new DomainException("Plot is already unlocked.");
        Status = PlotStatus.Empty;
        UnlockedAtUtc = nowUtc;
    }

    internal void Occupy(Guid occupantId)
    {
        if (Status == PlotStatus.Locked) throw new DomainException("Plot is locked.");
        if (Status == PlotStatus.Occupied) throw new DomainException("Plot is already occupied.");
        if (occupantId == Guid.Empty) throw new DomainException("Occupant is required.");
        Status = PlotStatus.Occupied;
        OccupantId = occupantId;
    }

    internal void Release(Guid occupantId)
    {
        if (Status != PlotStatus.Occupied || OccupantId != occupantId)
            throw new DomainException("Plot is not occupied by that occupant.");
        Status = PlotStatus.Empty;
        OccupantId = null;
    }
}
