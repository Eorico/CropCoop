using Domain.Common;

namespace Domain.Learning.ValueObjects;

public enum AttemptMode
{
    Practice = 0,
    Challenge = 1   // timed by the server from start to finish; fast, accurate runs earn a medal
}

public enum ChallengeMedal
{
    None = 0,
    Bronze = 1,
    Silver = 2,
    Gold = 3
}

// Finish times for each medal. A medal also needs at least MinAccuracy of the activity's points,
// so racing through with wrong answers earns nothing.
public sealed record ChallengeTargets
{
    public const double MinAccuracy = 0.8;

    public TimeSpan Gold { get; }
    public TimeSpan Silver { get; }
    public TimeSpan Bronze { get; }

    public ChallengeTargets(TimeSpan gold, TimeSpan silver, TimeSpan bronze)
    {
        if (gold <= TimeSpan.Zero || silver < gold || bronze < silver)
            throw new DomainException("Challenge times must be positive and gold <= silver <= bronze.");
        Gold = gold;
        Silver = silver;
        Bronze = bronze;
    }

    // 20 / 40 / 60 seconds per decision point.
    public static ChallengeTargets PerDecision(int decisions) => new(
        TimeSpan.FromSeconds(20 * decisions), TimeSpan.FromSeconds(40 * decisions), TimeSpan.FromSeconds(60 * decisions));

    public ChallengeMedal MedalFor(TimeSpan elapsed, int score, int maxScore)
    {
        if (maxScore <= 0 || score < Math.Ceiling(maxScore * MinAccuracy)) return ChallengeMedal.None;
        return elapsed <= Gold ? ChallengeMedal.Gold
             : elapsed <= Silver ? ChallengeMedal.Silver
             : elapsed <= Bronze ? ChallengeMedal.Bronze
             : ChallengeMedal.None;
    }
}

public sealed record ChallengeResult(ChallengeMedal Medal, TimeSpan Elapsed, int Score, int MaxScore);
