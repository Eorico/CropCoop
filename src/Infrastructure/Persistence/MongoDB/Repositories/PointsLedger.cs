using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Gamification.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

// Writes the ledger entry first: its unique SourceKey is the exactly-once gate. Only the request
// that inserted the entry adds to the balance, with an atomic $inc (no read-modify-write race).
// If the process dies between the two writes, the balance can be rebuilt from the ledger (Phase 6/9).
public sealed class PointsLedger : IPointsLedger
{
    private readonly IMongoCollection<PointsLedgerEntryDocument> _entries;
    private readonly IMongoCollection<LearnerDocument> _learners;

    public PointsLedger(MongoDbContext context)
    {
        _entries = context.Database.GetCollection<PointsLedgerEntryDocument>(Collections.PointsLedger);
        _learners = context.Database.GetCollection<LearnerDocument>(Collections.Learners);
    }

    public async Task<bool> AwardAsync(PointAward award, CancellationToken ct)
    {
        try
        {
            await MongoErrors.GuardUniqueAsync(() => _entries.InsertOneAsync(new PointsLedgerEntryDocument
            {
                Id = Guid.NewGuid(),
                LearnerId = award.LearnerId.Value,
                Amount = award.Amount,
                SourceKey = award.SourceKey,
                Reason = award.Reason,
                Origin = award.Origin,
                AtUtc = award.AtUtc
            }, cancellationToken: ct), "This award");
        }
        catch (UniqueConstraintViolationException)
        {
            // Already paid. A retry from the same origin is told "paid"; anyone else "not paid".
            var paid = await _entries.Find(d => d.SourceKey == award.SourceKey).FirstOrDefaultAsync(ct);
            return paid?.Origin == award.Origin;
        }

        await _learners.UpdateOneAsync(
            d => d.Id == award.LearnerId.Value,
            Builders<LearnerDocument>.Update.Inc(d => d.Points, award.Amount),
            cancellationToken: CancellationToken.None);   // the entry is written; finish the job
        return true;
    }
}
