using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Domain.Farms.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class FarmRepository : IFarmRepository
{
    private readonly IMongoCollection<FarmDocument> _collection;

    public FarmRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<FarmDocument>(Collections.Farms);

    public async Task<Farm?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.OwnerId == ownerId.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public Task AddAsync(Farm farm, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(farm, version: 1), cancellationToken: ct),
            "A farm for this learner");

    // Replace only if the stored version is the one we loaded, writing version + 1.
    public async Task UpdateAsync(Farm farm, CancellationToken ct)
    {
        var result = await _collection.ReplaceOneAsync(
            d => d.Id == farm.Id.Value && d.Version == farm.Version,
            ToDocument(farm, farm.Version + 1),
            cancellationToken: ct);

        if (result.MatchedCount == 0)
            throw new ConcurrencyConflictException("The farm was changed by another request. Reload and try again.");
    }

    private static FarmDocument ToDocument(Farm f, long version) => new()
    {
        Id = f.Id.Value,
        OwnerId = f.OwnerId.Value,
        Rows = f.Rows,
        Columns = f.Columns,
        CreatedAtUtc = f.CreatedAtUtc,
        Version = version,
        Plots = f.Plots.Select(p => new LandPlotDocument
        {
            Id = p.Id.Value, Row = p.Row, Column = p.Column, Status = p.Status.ToString(),
            UnlockCost = p.UnlockCost, UnlockedAtUtc = p.UnlockedAtUtc, OccupantId = p.OccupantId
        }).ToList()
    };

    private static Farm ToDomain(FarmDocument d) => Farm.FromPersistence(
        new FarmId(d.Id), new LearnerId(d.OwnerId), d.Rows, d.Columns, d.CreatedAtUtc,
        d.Plots.Select(p => LandPlot.FromPersistence(new PlotId(p.Id), p.Row, p.Column,
            Enum.Parse<PlotStatus>(p.Status), p.UnlockCost, p.UnlockedAtUtc, p.OccupantId)),
        d.Version);
}
