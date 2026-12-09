using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;
using Domain.Poultry.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class CoopRepository : ICoopRepository
{
    private readonly IMongoCollection<CoopDocument> _collection;

    public CoopRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<CoopDocument>(Collections.Coops);

    public async Task<Coop?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.OwnerId == ownerId.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : Coop.FromPersistence(new CoopId(doc.Id), new LearnerId(doc.OwnerId), doc.Capacity,
            doc.BuiltAtUtc, doc.LastCleanedAtUtc, doc.ChickenIds.Select(Guid.Parse),
            doc.CareLog.Select(PoultryRecords.ToDomain), doc.Version);
    }

    public Task AddAsync(Coop coop, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(coop, version: 1), cancellationToken: ct), "A coop for this learner");

    public async Task UpdateAsync(Coop coop, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(d => d.Id == coop.Id.Value && d.Version == coop.Version,
            ToDocument(coop, coop.Version + 1), cancellationToken: ct);
        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The coop was changed by another request. Reload and try again.");
    }

    private static CoopDocument ToDocument(Coop c, long version) => new()
    {
        Id = c.Id.Value,
        OwnerId = c.OwnerId.Value,
        Capacity = c.Capacity,
        BuiltAtUtc = c.BuiltAtUtc,
        LastCleanedAtUtc = c.LastCleanedAtUtc,
        ChickenIds = c.ChickenIds.Select(id => id.ToString()).ToList(),
        CareLog = c.CareLog.Select(PoultryRecords.ToDocument).ToList(),
        Version = version
    };
}

public sealed class ChickenRepository : IChickenRepository
{
    private readonly IMongoCollection<ChickenDocument> _collection;

    public ChickenRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<ChickenDocument>(Collections.Chickens);

    public async Task<Chicken?> GetByIdAsync(ChickenId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<Chicken>> ListByOwnerAsync(LearnerId ownerId, CancellationToken ct) =>
        (await _collection.Find(d => d.OwnerId == ownerId.Value).SortBy(d => d.AcquiredAtUtc).ToListAsync(ct))
            .Select(ToDomain).ToList();

    public Task AddAsync(Chicken chicken, CancellationToken ct) =>
        _collection.InsertOneAsync(ToDocument(chicken, version: 1), cancellationToken: ct);

    public async Task UpdateAsync(Chicken chicken, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(d => d.Id == chicken.Id.Value && d.Version == chicken.Version,
            ToDocument(chicken, chicken.Version + 1), cancellationToken: ct);
        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The bird was changed by another request. Reload and try again.");
    }

    private static ChickenDocument ToDocument(Chicken c, long version) => new()
    {
        Id = c.Id.Value,
        OwnerId = c.OwnerId.Value,
        CoopId = c.CoopId.Value,
        BreedCode = c.BreedCode,
        Name = c.Name,
        AcquiredAtUtc = c.AcquiredAtUtc,
        LastFedAtUtc = c.LastFedAtUtc,
        LastWateredAtUtc = c.LastWateredAtUtc,
        LayBankedTicks = c.LayBanked.Ticks,
        LayAnchorUtc = c.LayAnchorUtc,
        Collections = c.Collections,
        EggsCollected = c.EggsCollected,
        CollectionLog = c.CollectionLog.Select(e => new EggCollectionDocument { Eggs = e.Eggs, AtUtc = e.AtUtc }).ToList(),
        CareLog = c.CareLog.Select(PoultryRecords.ToDocument).ToList(),
        Version = version
    };

    private static Chicken ToDomain(ChickenDocument d) => Chicken.FromPersistence(
        new ChickenId(d.Id), new LearnerId(d.OwnerId), new CoopId(d.CoopId), d.BreedCode, d.Name, d.AcquiredAtUtc,
        d.LastFedAtUtc, d.LastWateredAtUtc, TimeSpan.FromTicks(d.LayBankedTicks), d.LayAnchorUtc, d.Collections,
        d.EggsCollected, d.CareLog.Select(PoultryRecords.ToDomain), d.Version,
        d.CollectionLog.Select(e => new EggCollection(e.Eggs, e.AtUtc)));
}

internal static class PoultryRecords
{
    public static PoultryCareRecordDocument ToDocument(PoultryCareRecord r) => new()
    {
        Action = r.Action.ToString(), Verdict = r.Verdict.ToString(), WasCorrect = r.WasCorrect, AtUtc = r.AtUtc
    };

    public static PoultryCareRecord ToDomain(PoultryCareRecordDocument d) => new(
        Enum.Parse<PoultryCareAction>(d.Action), Enum.Parse<PoultryVerdict>(d.Verdict), d.WasCorrect, d.AtUtc);
}
