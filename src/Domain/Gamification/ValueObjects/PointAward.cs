using Domain.Common;
using Domain.Identity.ValueObjects;

namespace Domain.Gamification.ValueObjects;

// One credit of points to a learner. SourceKey names what earned it (e.g. a decision in an activity);
// the ledger credits each SourceKey once, so retries and replays can never pay twice.
// Origin names the request flow that earns it (e.g. the attempt). Retries from the same origin
// are told "paid", while a different origin reaching an already-paid source is told "not paid".
public sealed record PointAward
{
    public LearnerId LearnerId { get; }
    public int Amount { get; }
    public string SourceKey { get; }
    public string Reason { get; }
    public DateTime AtUtc { get; }
    public string Origin { get; }

    public PointAward(LearnerId learnerId, int amount, string sourceKey, string reason, DateTime atUtc, string? origin = null)
    {
        if (learnerId.Value == Guid.Empty) throw new DomainException("A point award needs a learner.");
        if (amount <= 0) throw new DomainException("A point award must be positive.");
        if (string.IsNullOrWhiteSpace(sourceKey)) throw new DomainException("A point award needs a source key.");

        LearnerId = learnerId;
        Amount = amount;
        SourceKey = sourceKey;
        Reason = reason;
        AtUtc = atUtc;
        Origin = string.IsNullOrWhiteSpace(origin) ? sourceKey : origin;
    }
}
