using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

[BsonIgnoreExtraElements]
public sealed class MissionDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid SectionId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid TeacherId { get; set; }

    public string Title { get; set; } = default!;
    public string Description { get; set; } = "";
    public List<GoalDocument> Goals { get; set; } = new();
    public int RewardPoints { get; set; }
    public DateTime AssignedAtUtc { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public long Version { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class GoalDocument
{
    public string Kind { get; set; } = default!;
    public string? Code { get; set; }
    public int Count { get; set; }
}

// _id is "{missionId}:{learnerId}", so each learner completes a mission once.
[BsonIgnoreExtraElements]
public sealed class MissionCompletionDocument
{
    [BsonId]
    public string Id { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid MissionId { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public DateTime CompletedAtUtc { get; set; }
    public int PointsAwarded { get; set; }

    public static string KeyFor(Guid missionId, Guid learnerId) => $"{missionId}:{learnerId}";
}

// _id is "{learnerId}:{badgeCode}", so each badge is earned once.
[BsonIgnoreExtraElements]
public sealed class LearnerBadgeDocument
{
    [BsonId]
    public string Id { get; set; } = default!;

    [BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public string BadgeCode { get; set; } = default!;
    public DateTime EarnedAtUtc { get; set; }

    public static string KeyFor(Guid learnerId, string code) => $"{learnerId}:{code}";
}
