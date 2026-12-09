using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Poultry.ValueObjects;

namespace Domain.Poultry.Events;

public sealed record CoopBuilt(CoopId CoopId, LearnerId OwnerId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record ChickenAcquired(ChickenId ChickenId, LearnerId OwnerId, CoopId CoopId, string BreedCode) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record PoultryCared(LearnerId OwnerId, Guid SubjectId, PoultryCareOutcome Outcome) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record EggsCollected(ChickenId ChickenId, LearnerId OwnerId, int Eggs) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
