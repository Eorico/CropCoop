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
}
