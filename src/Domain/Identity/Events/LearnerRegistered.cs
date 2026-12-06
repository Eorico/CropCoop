using Domain.Common;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Events;

public sealed record LearnerRegistered(LearnerId LearnerId, SectionId SectionId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
