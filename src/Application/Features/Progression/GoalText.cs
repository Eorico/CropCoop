using Application.Abstractions.Catalog;
using Domain.Progression.ValueObjects;

namespace Application.Features.Progression;

public sealed record GoalProgressResponse(string Kind, string? Code, int Count, string Description, int Current, int Target,
    bool IsDone);

// Goals as learners and teachers read them.
public static class GoalText
{
    public static string Describe(Goal g, IActivityCatalog activities)
    {
        string Title(string? code) => code is null ? "any activity" : activities.Find(code)?.Title ?? code;
        string Times(int n) => n == 1 ? "" : $" {n} times";
        return g.Kind switch
        {
            GoalKind.CompleteActivity => $"Complete {Title(g.Code)}{Times(g.Count)}",
            GoalKind.CompleteActivityGroup => $"Complete every '{g.Code}' activity",
            GoalKind.PerfectActivity => $"Get full marks on {Title(g.Code)}{Times(g.Count)}",
            GoalKind.HarvestCrops => g.Code is null ? $"Harvest {g.Count} crop(s)" : $"Harvest {g.Count} {g.Code} crop(s)",
            GoalKind.CollectEggs => $"Collect {g.Count} egg(s)",
            GoalKind.EarnChallengeMedal => $"Earn a {g.Code} challenge medal (or better){Times(g.Count)}",
            GoalKind.CompleteMissions => $"Complete {g.Count} mission(s)",
            GoalKind.ReachLevel => $"Reach level {g.Count}",
            _ => g.Kind.ToString()
        };
    }

    public static GoalProgressResponse ToResponse(this GoalProgress p, IActivityCatalog activities) => new(
        p.Goal.Kind.ToString(), p.Goal.Code, p.Goal.Count, Describe(p.Goal, activities), p.Current, p.Target, p.IsDone);
}
