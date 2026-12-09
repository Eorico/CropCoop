using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class CropRepository : ICropRepository
{
    private readonly IMongoCollection<CropDocument> _collection;

    public CropRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<CropDocument>(Collections.Crops);

    public async Task<Crop?> GetByIdAsync(CropId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<Crop>> ListActiveByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        var docs = await _collection.Find(d => d.OwnerId == ownerId.Value && d.IsActive)
            .SortBy(d => d.PlantedAtUtc).ToListAsync(ct);
        return docs.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<Crop>> ListHarvestedByOwnerAsync(LearnerId ownerId, CancellationToken ct) =>
        (await _collection.Find(d => d.OwnerId == ownerId.Value && !d.IsActive).SortBy(d => d.HarvestedAtUtc).ToListAsync(ct))
            .Select(ToDomain).ToList();

    public Task AddAsync(Crop crop, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(crop, version: 1), cancellationToken: ct),
            "A growing crop on this plot");

    public async Task UpdateAsync(Crop crop, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(
            d => d.Id == crop.Id.Value && d.Version == crop.Version,
            ToDocument(crop, crop.Version + 1),
            cancellationToken: ct);

        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The crop was changed by another request. Reload and try again.");
    }

    public Task DeleteAsync(CropId id, CancellationToken ct) =>
        _collection.DeleteOneAsync(d => d.Id == id.Value, ct);

    private static CropDocument ToDocument(Crop c, long version) => new()
    {
        Id = c.Id.Value,
        OwnerId = c.OwnerId.Value,
        FarmId = c.FarmId.Value,
        PlotId = c.PlotId.Value,
        CropCode = c.CropCode,
        PlantedAtUtc = c.PlantedAtUtc,
        LastWateredAtUtc = c.LastWateredAtUtc,
        LastFertilizedAtUtc = c.LastFertilizedAtUtc,
        HarvestedAtUtc = c.HarvestedAtUtc,
        HarvestedQuantity = c.HarvestedQuantity,
        IsActive = !c.IsHarvested,
        CareLog = c.CareLog.Select(r => new CareRecordDocument
        {
            Action = r.Action.ToString(), Verdict = r.Verdict.ToString(), WasCorrect = r.WasCorrect, AtUtc = r.AtUtc
        }).ToList(),
        Version = version
    };

    private static Crop ToDomain(CropDocument d) => Crop.FromPersistence(
        new CropId(d.Id), new LearnerId(d.OwnerId), new FarmId(d.FarmId), new PlotId(d.PlotId), d.CropCode,
        d.PlantedAtUtc, d.LastWateredAtUtc, d.LastFertilizedAtUtc, d.HarvestedAtUtc, d.HarvestedQuantity,
        d.CareLog.Select(r => new CareRecord(Enum.Parse<CareAction>(r.Action), Enum.Parse<CareVerdict>(r.Verdict),
            r.WasCorrect, r.AtUtc)),
        d.Version);
}
