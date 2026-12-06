using Domain.Common;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Events;

public sealed record TeacherRegistered(TeacherId TeacherId) : IDomainEvent
{
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
