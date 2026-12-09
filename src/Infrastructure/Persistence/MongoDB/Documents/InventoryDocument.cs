using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// One document per learner (_id = learner id): the item counts and the keys of recent operations
// are saved together, so "apply once" and "change the counts" happen in one atomic write.
[BsonIgnoreExtraElements]
public sealed class InventoryDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public Dictionary<string, int> Holdings { get; set; } = new();
    public List<string> RecentOperations { get; set; } = new();
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public long Version { get; set; }
}
