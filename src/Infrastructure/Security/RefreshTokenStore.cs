using Application.Abstractions.Security;
using Domain.Identity.ValueObjects;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using MongoDB.Driver;

namespace Infrastructure.Security;

public sealed class RefreshTokenStore : IRefreshTokenStore
{
    private readonly IMongoCollection<RefreshTokenDocument> _collection;

    public RefreshTokenStore(MongoDbContext context)
        => _collection = context.Database.GetCollection<RefreshTokenDocument>(Collections.RefreshTokens);

    public Task AddAsync(RefreshTokenRecord token, CancellationToken ct) =>
        _collection.InsertOneAsync(ToDocument(token), cancellationToken: ct);

    // One atomic find-and-update: only an active token matches, and it is marked used in the
    // same operation, so a token can be consumed at most once even under concurrent requests.
    public async Task<RefreshTokenRecord?> TryConsumeAsync(string tokenHash, string replacedByHash,
        DateTime nowUtc, CancellationToken ct)
    {
        var f = Builders<RefreshTokenDocument>.Filter;
        var filter = f.Eq(d => d.TokenHash, tokenHash)
                   & f.Eq(d => d.RevokedAtUtc, null)
                   & f.Eq(d => d.ReplacedByHash, null)
                   & f.Gt(d => d.ExpiresAtUtc, nowUtc);
        var update = Builders<RefreshTokenDocument>.Update.Set(d => d.ReplacedByHash, replacedByHash);

        var before = await _collection.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<RefreshTokenDocument> { ReturnDocument = ReturnDocument.Before },
            ct);
        return before is null ? null : ToRecord(before);
    }

    public async Task<RefreshTokenRecord?> GetByHashAsync(string tokenHash, CancellationToken ct)
    {
        var doc = await _collection.Find(d => d.TokenHash == tokenHash).FirstOrDefaultAsync(ct);
        return doc is null ? null : ToRecord(doc);
    }

    public Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken ct)
    {
        var f = Builders<RefreshTokenDocument>.Filter;
        return _collection.UpdateManyAsync(
            f.Eq(d => d.FamilyId, familyId) & f.Eq(d => d.RevokedAtUtc, null),
            Builders<RefreshTokenDocument>.Update.Set(d => d.RevokedAtUtc, nowUtc),
            cancellationToken: ct);
    }

    private static RefreshTokenDocument ToDocument(RefreshTokenRecord r) => new()
    {
        TokenHash = r.TokenHash, UserId = r.UserId, Role = r.Role.ToString(), FamilyId = r.FamilyId,
        CreatedAtUtc = r.CreatedAtUtc, ExpiresAtUtc = r.ExpiresAtUtc,
        RevokedAtUtc = r.RevokedAtUtc, ReplacedByHash = r.ReplacedByHash
    };

    private static RefreshTokenRecord ToRecord(RefreshTokenDocument d) => new(
        d.TokenHash, d.UserId, Enum.Parse<Role>(d.Role), d.FamilyId, d.CreatedAtUtc, d.ExpiresAtUtc,
        d.RevokedAtUtc, d.ReplacedByHash);
}
