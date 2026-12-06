using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// Only the SHA-256 hash of a refresh token is stored, never the token itself.
[BsonIgnoreExtraElements]
public sealed class RefreshTokenDocument
{
    [BsonId]
    public string TokenHash { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid UserId { get; set; }

    public string Role { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid FamilyId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByHash { get; set; }
}
