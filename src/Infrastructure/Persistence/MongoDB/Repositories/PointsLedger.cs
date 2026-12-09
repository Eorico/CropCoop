using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

// The ledger is the source of truth; learners.Points is a cache of its total.
//
// An award is three steps, each safe to repeat:
//   1. insert the entry with Applied = false. Its unique SourceKey is the exactly-once gate.
//   2. add the amount to the balance, only if the entry id is not already in the learner's
//      RecentAwards (the $inc and the $push are one atomic update, so it can't count twice).
//   3. mark the entry Applied.
// If the process stops after step 1 or 2, SettleAsync finds the entry (still Applied = false)
// and finishes steps 2 and 3. That closes the gap the Phase 4A ledger left open.
public sealed class PointsLedger : IPointsLedger
{
    // Comfortably more than the awards that could be pending at once for one learner.
    private const int RememberedAwards = 100;

    private readonly IMongoCollection<PointsLedgerEntryDocument> _entries;
    private readonly IMongoCollection<LearnerDocument> _learners;

    public PointsLedger(MongoDbContext context)
    {
        _entries = context.Database.GetCollection<PointsLedgerEntryDocument>(Collections.PointsLedger);
        _learners = context.Database.GetCollection<LearnerDocument>(Collections.Learners);
    }

    public async Task<bool> AwardAsync(PointAward award, CancellationToken ct)
    {
        var entry = new PointsLedgerEntryDocument
        {
            Id = Guid.NewGuid(),
            LearnerId = award.LearnerId.Value,
            Amount = award.Amount,
            SourceKey = award.SourceKey,
            Reason = award.Reason,
            Origin = award.Origin,
            AtUtc = award.AtUtc,
            Applied = false
        };

        try
        {
            await MongoErrors.GuardUniqueAsync(() => _entries.InsertOneAsync(entry, cancellationToken: ct), "This award");
        }
        catch (UniqueConstraintViolationException)
        {
            // Already paid. A retry from the same origin is told "paid"; anyone else "not paid".
            var paid = await _entries.Find(d => d.SourceKey == award.SourceKey).FirstOrDefaultAsync(ct);
            if (paid?.Applied == false) await ApplyAsync(paid, CancellationToken.None);   // finish a cut-short award
            return paid?.Origin == award.Origin;
        }

        await ApplyAsync(entry, CancellationToken.None);   // the entry is written; finish the job
        return true;
    }

    public async Task<int> SettleAsync(LearnerId learnerId, CancellationToken ct)
    {
        var pending = await _entries.Find(d => d.LearnerId == learnerId.Value && d.Applied == false).ToListAsync(ct);
        foreach (var entry in pending) await ApplyAsync(entry, ct);

        var totals = await _entries.Aggregate()
            .Match(d => d.LearnerId == learnerId.Value)
            .Group(d => d.LearnerId, g => new { Total = g.Sum(d => d.Amount) })
            .ToListAsync(ct);
        return totals.Count == 0 ? 0 : totals[0].Total;
    }

    public async Task<PointsHistoryPage> HistoryAsync(LearnerId learnerId, int page, int pageSize, CancellationToken ct)
    {
        var filter = Builders<PointsLedgerEntryDocument>.Filter.Eq(d => d.LearnerId, learnerId.Value);
        var total = await _entries.CountDocumentsAsync(filter, cancellationToken: ct);
        var docs = await _entries.Find(filter)
            .SortByDescending(d => d.AtUtc).ThenByDescending(d => d.Id)
            .Skip((page - 1) * pageSize).Limit(pageSize)
            .ToListAsync(ct);
        return new PointsHistoryPage(
            docs.Select(d => new PointsEntry(d.Amount, d.Reason, d.SourceKey, d.AtUtc)).ToList(), page, pageSize, total);
    }

    private async Task ApplyAsync(PointsLedgerEntryDocument entry, CancellationToken ct)
    {
        var id = entry.Id.ToString();
        await _learners.UpdateOneAsync(
            Builders<LearnerDocument>.Filter.Eq(d => d.Id, entry.LearnerId)
                & Builders<LearnerDocument>.Filter.Ne("RecentAwards", id),
            Builders<LearnerDocument>.Update
                .Inc(d => d.Points, entry.Amount)
                .PushEach(d => d.RecentAwards, new[] { id }, slice: -RememberedAwards),
            cancellationToken: ct);

        await _entries.UpdateOneAsync(d => d.Id == entry.Id,
            Builders<PointsLedgerEntryDocument>.Update.Set(d => d.Applied, true), cancellationToken: ct);
    }
}
