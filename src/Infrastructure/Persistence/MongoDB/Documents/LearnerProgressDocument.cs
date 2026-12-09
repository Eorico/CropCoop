using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

// The learner_progress read model (_id = learner id). Rebuildable at any time from the source records.
[BsonIgnoreExtraElements]
public sealed class LearnerProgressDocument
{
    [BsonId, BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid SectionId { get; set; }

    public string Name { get; set; } = default!;
    public long Generation { get; set; }
    public List<ActivityProgressDocument> Activities { get; set; } = new();
    public List<AttemptSummaryDocument> RecentAttempts { get; set; } = new();
    public List<CompletedMissionDocument> Missions { get; set; } = new();
    public List<EarnedBadgeDocument> Badges { get; set; } = new();
    public DateTime? LastActiveAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ActivityProgressDocument
{
    public string Code { get; set; } = default!;
    public int Attempts { get; set; }
    public int BestScore { get; set; }
    public int LastScore { get; set; }
    public int MaxScore { get; set; }
    public int CorrectAnswers { get; set; }
    public int IncorrectAnswers { get; set; }
    public string BestMedal { get; set; } = "None";
    public DateTime LastCompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class AttemptSummaryDocument
{
    [BsonRepresentation(BsonType.String)]
    public Guid AttemptId { get; set; }

    public string ActivityCode { get; set; } = default!;
    public string Mode { get; set; } = "Practice";
    public int Score { get; set; }
    public int MaxScore { get; set; }
    public string Medal { get; set; } = "None";
    public double? ElapsedSeconds { get; set; }
    public List<AnswerOutcomeDocument> Answers { get; set; } = new();
    public DateTime CompletedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class AnswerOutcomeDocument
{
    public string DecisionPointId { get; set; } = default!;
    public bool IsCorrect { get; set; }
    public int PointsEarned { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class CompletedMissionDocument
{
    [BsonRepresentation(BsonType.String)]
    public Guid MissionId { get; set; }

    public DateTime CompletedAtUtc { get; set; }
    public int PointsAwarded { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class EarnedBadgeDocument
{
    public string Code { get; set; } = default!;
    public DateTime EarnedAtUtc { get; set; }
}
