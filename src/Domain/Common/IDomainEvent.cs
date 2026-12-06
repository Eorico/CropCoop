namespace Domain.Common;

// Marker for things that happened in the domain. Kept framework-free:
// the Application layer adapts these to MediatR notifications if needed.
public interface IDomainEvent
{
    DateTime OccurredOnUtc { get; }
}
