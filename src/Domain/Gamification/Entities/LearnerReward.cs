using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Gamification.Entities;

// A reward a learner has claimed. One per learner per reward (the store enforces it).
// ItemsDelivered records that a resource pack's items reached the inventory, so a claim that
// was interrupted half-way is finished on retry, and a finished one never delivers twice.
public sealed class LearnerReward
{
    public LearnerId LearnerId { get; private set; }
    public string RewardCode { get; private set; } = default!;
    public DateTime ClaimedAtUtc { get; private set; }
    public bool ItemsDelivered { get; private set; }

    private LearnerReward() { }

    public static LearnerReward Claim(LearnerId learnerId, RewardDefinition reward, LevelStanding standing, DateTime nowUtc)
    {
        if (!reward.IsUnlockedFor(standing))
            throw new DomainException($"Reward '{reward.Code}' is not unlocked yet.");
        return new LearnerReward
        {
            LearnerId = learnerId,
            RewardCode = reward.Code,
            ClaimedAtUtc = nowUtc,
            ItemsDelivered = reward.Items.Count == 0
        };
    }

    public static LearnerReward FromPersistence(LearnerId learnerId, string rewardCode, DateTime claimedAtUtc, bool itemsDelivered) =>
        new() { LearnerId = learnerId, RewardCode = rewardCode, ClaimedAtUtc = claimedAtUtc, ItemsDelivered = itemsDelivered };

    public void MarkItemsDelivered() => ItemsDelivered = true;
}
