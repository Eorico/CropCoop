using Application.Abstractions.Persistence.Repositories;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Persistence.MongoDB.Repositories;

public sealed class TeacherRepository : ITeacherRepository
{
    private readonly IMongoCollection<TeacherDocument> _collection;

    public TeacherRepository(MongoDbContext context)
        => _collection = context.Database.GetCollection<TeacherDocument>(Collections.Teachers);

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken ct) =>
        await _collection.Find(d => d.Email == email).AnyAsync(ct);

    public async Task<Teacher?> GetByEmailAsync(string email, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Email == email).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public async Task<Teacher?> GetByIdAsync(TeacherId id, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.Id == id.Value).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToDomain(doc);
    }

    public Task AddAsync(Teacher teacher, CancellationToken ct) =>
        MongoErrors.GuardUniqueAsync(
            () => _collection.InsertOneAsync(ToDocument(teacher), cancellationToken: ct),
            "An account with this email");

    private static TeacherDocument ToDocument(Teacher t) => new()
    {
        Id = t.Id.Value, Name = t.Name, Email = t.Email.Value,
        PasswordHash = t.PasswordHash, CreatedAtUtc = t.CreatedAtUtc
    };

    private static Teacher ToDomain(TeacherDocument d) => Teacher.FromPersistence(
        new TeacherId(d.Id), d.Name, Email.Create(d.Email), d.PasswordHash, d.CreatedAtUtc);
}
