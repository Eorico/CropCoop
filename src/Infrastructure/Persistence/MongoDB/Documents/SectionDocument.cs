using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

[BsonIgnoreExtraElements]
public sealed class SectionDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    public string Name { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid TeacherId { get; set; }

    public string JoinCode { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
}
