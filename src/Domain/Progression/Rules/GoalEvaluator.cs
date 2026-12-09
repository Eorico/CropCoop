using Domain.Learning.ValueObjects;
using Domain.Progression.ValueObjects;

namespace Domain.Progression.Rules;

// Measures goals against a learner's facts. Only what happened at or after `sinceUtc` counts
// (a mission counts work done after it was assigned; badges count everything). Levels are a state.
public static class GoalEvaluator
{
    public static GoalProgress Measure(Goal goal, LearnerFacts facts, DateTime sinceUtc, IReadOnlyCollection<string> activityCodes)
    {
        var activities = facts.Activities.Where(a => a.CompletedAtUtc >= sinceUtc).ToList();

        return goal.Kind switch
        {
            GoalKind.CompleteActivity => Progress(goal,
                activities.Count(a => goal.Code is null || Same(a.Code, goal.Code)), goal.Count),

            GoalKind.CompleteActivityGroup => GroupProgress(goal, activities, activityCodes),

            GoalKind.PerfectActivity => Progress(goal,
                activities.Count(a => a.IsPerfect && (goal.Code is null || Same(a.Code, goal.Code))), goal.Count),

            GoalKind.HarvestCrops => Progress(goal,
                facts.Harvests.Count(h => h.AtUtc >= sinceUtc && (goal.Code is null || Same(h.CropCode, goal.Code))), goal.Count),

            GoalKind.CollectEggs => Progress(goal,
                facts.EggCollections.Where(e => e.AtUtc >= sinceUtc).Sum(e => e.Eggs), goal.Count),

            GoalKind.EarnChallengeMedal => Progress(goal,
                activities.Count(a => a.Medal >= Enum.Parse<ChallengeMedal>(goal.Code!, true)), goal.Count),

            GoalKind.CompleteMissions => Progress(goal,
                facts.MissionsCompletedAtUtc.Count(at => at >= sinceUtc), goal.Count),

            GoalKind.ReachLevel => Progress(goal, facts.Level, goal.Count),

            _ => Progress(goal, 0, goal.Count)
        };
    }

    public static IReadOnlyList<GoalProgress> MeasureAll(IEnumerable<Goal> goals, LearnerFacts facts, DateTime sinceUtc,
        IReadOnlyCollection<string> activityCodes) =>
        goals.Select(g => Measure(g, facts, sinceUtc, activityCodes)).ToList();

    // Every activity whose code starts with the prefix, each completed at least once.
    private static GoalProgress GroupProgress(Goal goal, IReadOnlyList<CompletedActivity> done, IReadOnlyCollection<string> codes)
    {
        var group = codes.Where(c => c.StartsWith(goal.Code!, StringComparison.OrdinalIgnoreCase)).ToList();
        var completed = group.Count(c => done.Any(a => Same(a.Code, c)));
        return Progress(goal, completed, Math.Max(1, group.Count));
    }

    private static GoalProgress Progress(Goal goal, int current, int target) => new(goal, Math.Min(current, target), target);

    private static bool Same(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
