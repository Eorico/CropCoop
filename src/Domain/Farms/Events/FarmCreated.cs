using Domain.Common;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Farms.Events;

public sealed record FarmCreated(FarmId FarmId, LearnerId OwnerId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
