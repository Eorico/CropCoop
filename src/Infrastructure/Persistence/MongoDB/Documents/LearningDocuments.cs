using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

[BsonIgnoreExtraElements]
public sealed class AttemptSessionDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public string ActivityCode { get; set; } = default!;
    public int ActivityVersion { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public int MaxScore { get; set; }
    public int Score { get; set; }

    // True until every decision is answered; backs "one open attempt per activity" (unique index).
    public bool IsOpen { get; set; }

    // "Practice" or "Challenge" (missing on older attempts = Practice).
    public string? Mode { get; set; }

    public List<DecisionResponseDocument> Responses { get; set; } = new();
    public long Version { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class DecisionResponseDocument
{
    public string DecisionPointId { get; set; } = default!;
    public List<string> OptionIds { get; set; } = new();
    public bool IsCorrect { get; set; }
    public double Credit { get; set; }
    public int PointsEarned { get; set; }
    public string Feedback { get; set; } = default!;
    public long ElapsedMs { get; set; }
    public DateTime AnsweredAtUtc { get; set; }
}

// One line of the points ledger. SourceKey is unique: that is what makes awards exactly-once.
[BsonIgnoreExtraElements]
public sealed class PointsLedgerEntryDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public int Amount { get; set; }
    public string SourceKey { get; set; } = default!;
    public string Reason { get; set; } = default!;
    public string Origin { get; set; } = default!;
    public DateTime AtUtc { get; set; }

    // false while the entry's points are not yet on the balance; true once they are.
    // Missing (entries from before this field) counts as applied.
    public bool? Applied { get; set; }
}
