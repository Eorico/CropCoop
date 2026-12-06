namespace Application.Behaviors.Idempotency;

// A value-changing command that must take effect at most once per key,
// even when the client retries (e.g. scored decisions, harvests, point awards).
public interface IIdempotentCommand
{
    string IdempotencyKey { get; }
}
