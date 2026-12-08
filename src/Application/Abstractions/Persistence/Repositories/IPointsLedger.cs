using Domain.Gamification.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

// The authoritative record of points. Every credit is written as a ledger entry and added to
// the learner's balance. Each SourceKey is credited at most once, however often it is retried.
public interface IPointsLedger
{
    // True if this award's points are on the balance for its origin: credited now, or already
    // credited by an earlier request with the same origin (a retry). False if the source was
    // already paid for by a different origin (e.g. an earlier attempt). Never credits twice.
    Task<bool> AwardAsync(PointAward award, CancellationToken ct);
}
