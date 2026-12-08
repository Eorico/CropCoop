using Domain.Common;
using Domain.Farms.ValueObjects;

namespace Domain.Farms.Events;

public sealed record PlotUnlocked(FarmId FarmId, PlotId PlotId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
