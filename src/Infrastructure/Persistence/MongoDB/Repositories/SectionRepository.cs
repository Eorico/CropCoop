using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class SectionRepository : ISectionRepository
{
    private readonly IMongoCollection<SectionDocument> _collection;

    public SectionRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<SectionDocument>(Collections.Sections);

    public async Task<Section?> GetByIdAsync(SectionId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<Section?> GetByJoinCodeAsync(JoinCode code, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.JoinCode == code.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<bool> JoinCodeExistsAsync(JoinCode code, CancellationToken ct) =>
        await _collection.Find(d => d.JoinCode == code.Value).AnyAsync(ct);

    public async Task<IReadOnlyList<Section>> ListByTeacherAsync(TeacherId teacherId, CancellationToken ct)
    {
        var docs = await _collection.Find(d => d.TeacherId == teacherId.Value)
            .SortBy(d => d.CreatedAtUtc).ToListAsync(ct);
        return docs.Select(ToDomain).ToList();
    }

    public Task AddAsync(Section section, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(section), cancellationToken: ct),
            "A section with this join code");

    private static SectionDocument ToDocument(Section s) => new()
    {
        Id = s.Id.Value, Name = s.Name, TeacherId = s.TeacherId.Value,
        JoinCode = s.JoinCode.Value, CreatedAtUtc = s.CreatedAtUtc
    };

    private static Section ToDomain(SectionDocument d) => Section.FromPersistence(
        new SectionId(d.Id), d.Name, new TeacherId(d.TeacherId), JoinCode.Create(d.JoinCode), d.CreatedAtUtc);
}
