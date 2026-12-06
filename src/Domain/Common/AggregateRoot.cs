namespace Domain.Common;

// An aggregate root is the only entry point into its aggregate.
public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
}
