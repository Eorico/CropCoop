using Domain.Common;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Events;

public sealed record SectionCreated(SectionId SectionId, TeacherId TeacherId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
