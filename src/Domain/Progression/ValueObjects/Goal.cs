using Domain.Common;

namespace Domain.Progression.ValueObjects;

// What a learner must do. Missions are made of goals, and so are badges.
public enum GoalKind
{
    CompleteActivity = 0,        // Code = activity code (none = any activity); Count = completed attempts
    CompleteActivityGroup = 1,   // Code = activity code prefix (e.g. "poultry-"); every activity in it, once
    PerfectActivity = 2,         // Count = attempts finished with full marks (Code = activity, optional)
    HarvestCrops = 3,            // Count = harvests (Code = crop, optional)
    CollectEggs = 4,             // Count = eggs
    EarnChallengeMedal = 5,      // Code = Bronze/Silver/Gold (that medal or better); Count = how many
    CompleteMissions = 6,        // Count = missions completed
    ReachLevel = 7               // Count = the level
}

public sealed record Goal
{
    public const int MaxCount = 500;

    public GoalKind Kind { get; }
    public string? Code { get; }
    public int Count { get; }

    public Goal(GoalKind kind, string? code, int count)
    {
        if (!Enum.IsDefined(kind)) throw new DomainException("Unknown goal kind.");
        if (count < 1 || count > MaxCount) throw new DomainException($"A goal's count must be 1 to {MaxCount}.");
        if (kind is GoalKind.CompleteActivityGroup or GoalKind.EarnChallengeMedal && string.IsNullOrWhiteSpace(code))
            throw new DomainException($"A {kind} goal needs a code.");
        if (kind == GoalKind.EarnChallengeMedal && !Enum.TryParse<Learning.ValueObjects.ChallengeMedal>(code, true, out _))
            throw new DomainException("A medal goal's code must be Bronze, Silver or Gold.");

        Kind = kind;
        Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim();
        Count = count;
    }

    public static Goal Activity(string? code, int times = 1) => new(GoalKind.CompleteActivity, code, times);
    public static Goal Harvest(int count, string? crop = null) => new(GoalKind.HarvestCrops, crop, count);
    public static Goal Eggs(int count) => new(GoalKind.CollectEggs, null, count);
    public static Goal Level(int level) => new(GoalKind.ReachLevel, null, level);
}

public sealed record GoalProgress(Goal Goal, int Current, int Target)
{
    public bool IsDone => Current >= Target;
}
