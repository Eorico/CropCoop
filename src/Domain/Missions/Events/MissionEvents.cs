using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Missions.ValueObjects;

namespace Domain.Missions.Events;

public sealed record MissionAssigned(MissionId MissionId, SectionId SectionId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
