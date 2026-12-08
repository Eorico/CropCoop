using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// One document per farm, with its plots embedded: the farm is changed as a whole.
[BsonIgnoreExtraElements]
public sealed class FarmDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid OwnerId { get; set; }

    public int Rows { get; set; }
    public int Columns { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public List<LandPlotDocument> Plots { get; set; } = new();

    // Optimistic-concurrency version; bumped on every save.
    public long Version { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class LandPlotDocument
{
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    public int Row { get; set; }
    public int Column { get; set; }
    public string Status { get; set; } = default!;
    public int UnlockCost { get; set; }
    public DateTime? UnlockedAtUtc { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid? OccupantId { get; set; }
}
