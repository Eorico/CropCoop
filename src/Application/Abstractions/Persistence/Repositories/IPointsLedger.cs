using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Application.Abstractions.Persistence.Repositories;

// The authoritative record of points. Every credit is written as a ledger entry and added to
// the learner's balance. Each SourceKey is credited at most once, however often it is retried.
public interface IPointsLedger
{
    // True if this award's points are on the balance for its origin: credited now, or already
    // credited by an earlier request with the same origin (a retry). False if the source was
    // already paid for by a different origin (e.g. an earlier attempt). Never credits twice.
    Task<bool> AwardAsync(PointAward award, CancellationToken ct);

    // The learner's authoritative total: the sum of their ledger entries. First finishes any award
    // whose entry was written but whose balance update was cut short (e.g. a crash between the two),
    // so afterwards the stored balance equals the ledger. Safe to call any time, any number of times.
    Task<int> SettleAsync(LearnerId learnerId, CancellationToken ct);

    // Newest first.
    Task<PointsHistoryPage> HistoryAsync(LearnerId learnerId, int page, int pageSize, CancellationToken ct);
}

public sealed record PointsEntry(int Amount, string Reason, string SourceKey, DateTime AtUtc);

public sealed record PointsHistoryPage(IReadOnlyList<PointsEntry> Entries, int Page, int PageSize, long TotalEntries);
