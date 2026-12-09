using Domain.Identity.ValueObjects;

namespace Application.Features.Learning.Common;

// Ledger source keys for learning points. A decision point's points are earned once per learner
// (the first time it scores), and each activity's completion bonus once per learner, so repeating
// an activity to practise never pays twice.
public static class LearningPoints
{
    public static string ForDecision(LearnerId learner, string activityCode, string decisionPointId) =>
        $"learning:{learner.Value}:{activityCode}:{decisionPointId}";

    public static string ForCompletion(LearnerId learner, string activityCode) =>
        $"learning:{learner.Value}:{activityCode}:complete";

    // Challenge medals pay by tier, each tier once per learner per activity: bronze 3, silver +3,
    // gold +4. Earning gold straight away pays all three (10); a later better medal pays only the rest.
    public static readonly IReadOnlyList<(Domain.Learning.ValueObjects.ChallengeMedal Tier, int Points)> MedalTiers = new[]
    {
        (Domain.Learning.ValueObjects.ChallengeMedal.Bronze, 3),
        (Domain.Learning.ValueObjects.ChallengeMedal.Silver, 3),
        (Domain.Learning.ValueObjects.ChallengeMedal.Gold, 4),
    };

    public static string ForMedalTier(LearnerId learner, string activityCode, Domain.Learning.ValueObjects.ChallengeMedal tier) =>
        $"challenge:{learner.Value}:{activityCode}:{tier.ToString().ToLowerInvariant()}";
}
