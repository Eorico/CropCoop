using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Infrastructure.Persistence.MongoDB.Documents;

[BsonIgnoreExtraElements]
public sealed class LearnerRewardDocument
{
    [BsonId]
    public string Id { get; set; } = default!;   // "{learnerId}:{rewardCode}"

    [BsonRepresentation(BsonType.String)]
    public Guid LearnerId { get; set; }

    public string RewardCode { get; set; } = default!;
    public DateTime ClaimedAtUtc { get; set; }
    public bool ItemsDelivered { get; set; }

    public static string KeyFor(Guid learnerId, string rewardCode) => $"{learnerId}:{rewardCode}";
}
