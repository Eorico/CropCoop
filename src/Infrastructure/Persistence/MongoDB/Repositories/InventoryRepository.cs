using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.ValueObjects;
using Domain.Inventory.Entities;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class InventoryRepository : IInventoryRepository
{
    private readonly IMongoCollection<InventoryDocument> _collection;

    public InventoryRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<InventoryDocument>(Collections.Inventories);

    public async Task<LearnerInventory?> GetAsync(LearnerId learnerId, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.LearnerId == learnerId.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : LearnerInventory.FromPersistence(new LearnerId(doc.LearnerId), doc.Holdings,
            doc.RecentOperations, doc.CreatedAtUtc, doc.UpdatedAtUtc, doc.Version);
    }

    public Task AddAsync(LearnerInventory inventory, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(inventory, version: 1), cancellationToken: ct),
            "An inventory for this learner");

    public async Task UpdateAsync(LearnerInventory inventory, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(
            d => d.LearnerId == inventory.Id.Value && d.Version == inventory.Version,
            ToDocument(inventory, inventory.Version + 1),
            cancellationToken: ct);

        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The inventory was changed by another request. Reload and try again.");
    }

    private static InventoryDocument ToDocument(LearnerInventory i, long version) => new()
    {
        LearnerId = i.Id.Value,
        Holdings = i.Holdings.ToDictionary(h => h.Key, h => h.Value),
        RecentOperations = i.RecentOperations.ToList(),
        CreatedAtUtc = i.CreatedAtUtc,
        UpdatedAtUtc = i.UpdatedAtUtc,
        Version = version
    };
}
