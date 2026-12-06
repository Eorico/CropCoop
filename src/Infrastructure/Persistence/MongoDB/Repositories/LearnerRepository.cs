using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class LearnerRepository : ILearnerRepository
{
    private readonly IMongoCollection<LearnerDocument> _collection;

    public LearnerRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<LearnerDocument>(Collections.Learners);

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken ct) =>
        await _collection.Find(d => d.Email == email).AnyAsync(ct);

    public async Task<Learner?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Email == email).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<Learner?> GetByIdAsync(LearnerId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<IReadOnlyList<Learner>> ListBySectionAsync(SectionId sectionId, CancellationToken ct)
    {
        var docs = await _collection.Find(d => d.SectionId == sectionId.Value).ToListAsync(ct);
        return docs.Select(ToDomain).ToList();
    }

    public Task AddAsync(Learner learner, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(learner), cancellationToken: ct),
            "An account with this email");

    private static LearnerDocument ToDocument(Learner l) => new()
    {
        Id = l.Id.Value, Name = l.Name, SectionId = l.SectionId.Value, Email = l.Email.Value,
        PasswordHash = l.PasswordHash, Role = l.Role.ToString(),
        Points = l.Points, CreatedAtUtc = l.CreatedAtUtc
    };

    // Rehydrates every stored field so id, role, points and timestamp round-trip exactly.
    private static Learner ToDomain(LearnerDocument d) => Learner.FromPersistence(
        new LearnerId(d.Id), d.Name, new SectionId(d.SectionId), Email.Create(d.Email), d.PasswordHash,
        Enum.Parse<Role>(d.Role), d.Points, d.CreatedAtUtc);
}
