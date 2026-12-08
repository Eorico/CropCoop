namespace Domain.Common;

// An aggregate root is the only entry point into its aggregate.
public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    // Optimistic-concurrency version, as stored. The repository saves only if the stored
    // version still matches, then bumps it, so two overlapping writes can't both win.
    public long Version { get; private set; }

    protected void RestoreVersion(long version) => Version = version;
}
