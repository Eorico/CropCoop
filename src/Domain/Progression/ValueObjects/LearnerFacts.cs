using Domain.Learning.ValueObjects;

namespace Domain.Progression.ValueObjects;

// What a learner has done, taken from the server's own records (never from the client).
// Goals are checked against these facts.
public sealed record LearnerFacts(
    IReadOnlyList<CompletedActivity> Activities,
    IReadOnlyList<HarvestFact> Harvests,
    IReadOnlyList<EggFact> EggCollections,
    IReadOnlyList<DateTime> MissionsCompletedAtUtc,
    int Level)
{
    public static LearnerFacts Empty(int level = 1) =>
        new(Array.Empty<CompletedActivity>(), Array.Empty<HarvestFact>(), Array.Empty<EggFact>(), Array.Empty<DateTime>(), level);
}

public sealed record CompletedActivity(string Code, int Score, int MaxScore, ChallengeMedal Medal, DateTime CompletedAtUtc)
{
    public bool IsPerfect => MaxScore > 0 && Score >= MaxScore;
}

public sealed record HarvestFact(string CropCode, int Quantity, DateTime AtUtc);

public sealed record EggFact(int Eggs, DateTime AtUtc);
