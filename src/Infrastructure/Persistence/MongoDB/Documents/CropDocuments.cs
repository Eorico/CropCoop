using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// One document per planting. Stage and moisture are never stored: they are worked out from these times.
[BsonIgnoreExtraElements]
public sealed class CropDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid OwnerId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid FarmId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid PlotId { get; set; }

    public string CropCode { get; set; } = default!;
    public DateTime PlantedAtUtc { get; set; }
    public DateTime LastWateredAtUtc { get; set; }
    public DateTime? LastFertilizedAtUtc { get; set; }
    public DateTime? HarvestedAtUtc { get; set; }
    public int? HarvestedQuantity { get; set; }

    // True until harvested; backs the "one growing crop per plot" unique index.
    public bool IsActive { get; set; }

    public List<CareRecordDocument> CareLog { get; set; } = new();
    public long Version { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class CareRecordDocument
{
    public string Action { get; set; } = default!;
    public string Verdict { get; set; } = default!;
    public bool WasCorrect { get; set; }
    public DateTime AtUtc { get; set; }
}
