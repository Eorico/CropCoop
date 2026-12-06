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
    public int Points { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
