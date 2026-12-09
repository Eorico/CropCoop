using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

[BsonIgnoreExtraElements]
public sealed class CoopDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid OwnerId { get; set; }

    public int Capacity { get; set; }
    public DateTime BuiltAtUtc { get; set; }
    public DateTime LastCleanedAtUtc { get; set; }
    public List<string> ChickenIds { get; set; } = new();
    public List<PoultryCareRecordDocument> CareLog { get; set; } = new();
    public long Version { get; set; }
}

// Hunger, thirst, age and eggs are never stored: they are worked out from these times.
[BsonIgnoreExtraElements]
public sealed class ChickenDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid OwnerId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid CoopId { get; set; }

    public string BreedCode { get; set; } = default!;
    public string Name { get; set; } = default!;
    public DateTime AcquiredAtUtc { get; set; }
    public DateTime LastFedAtUtc { get; set; }
    public DateTime LastWateredAtUtc { get; set; }
    public long LayBankedTicks { get; set; }
    public DateTime LayAnchorUtc { get; set; }
    public int Collections { get; set; }
    public int EggsCollected { get; set; }
    public List<EggCollectionDocument> CollectionLog { get; set; } = new();
    public List<PoultryCareRecordDocument> CareLog { get; set; } = new();
    public long Version { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class EggCollectionDocument
{
    public int Eggs { get; set; }
    public DateTime AtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class PoultryCareRecordDocument
{
    public string Action { get; set; } = default!;
    public string Verdict { get; set; } = default!;
    public bool WasCorrect { get; set; }
    public DateTime AtUtc { get; set; }
}
