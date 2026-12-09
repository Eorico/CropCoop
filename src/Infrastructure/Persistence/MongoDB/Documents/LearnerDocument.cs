using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// The persistence shape, kept separate from the domain entity.
[BsonIgnoreExtraElements]
public sealed class LearnerDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    public string Name { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid SectionId { get; set; }

    public string Email { get; set; } = default!;
    public string PasswordHash { get; set; } = default!;
    public string Role { get; set; } = default!;
    // A cache of the ledger total, kept in step by PointsLedger (the ledger is authoritative).
    public int Points { get; set; }

    // Ids of the latest ledger entries added to Points, so adding one is safe to repeat.
    public List<string> RecentAwards { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; }
}
