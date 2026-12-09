using Domain.Common;
using Domain.Gamification.Rules;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Domain.Missions.Entities;
using Domain.Progression.Rules;
using Domain.Progression.ValueObjects;

namespace Domain.Tests;

public class ChallengeTests
{
    private static readonly ChallengeTargets Targets = ChallengeTargets.PerDecision(2);   // 40 / 80 / 120 s

    [Theory]
    [InlineData(40, 10, "Gold")]       // exactly on the gold time
    [InlineData(41, 10, "Silver")]
    [InlineData(80, 10, "Silver")]
    [InlineData(81, 10, "Bronze")]
    [InlineData(120, 10, "Bronze")]
    [InlineData(121, 10, "None")]      // too slow
    [InlineData(5, 8, "Gold")]         // 80% is enough
    [InlineData(5, 7, "None")]         // fast but under 80% right
    public void Medals_follow_time_and_accuracy(int seconds, int score, string medal) =>
        Assert.Equal(medal, Targets.MedalFor(TimeSpan.FromSeconds(seconds), score, 10).ToString());

    [Fact]
    public void Targets_must_be_ordered() =>
        Assert.Throws<DomainException>(() => new ChallengeTargets(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(60)));

    private static Activity TwoQuestions() => new("quiz", 1, "Quiz", "C", "D", new[]
    {
        new DecisionPoint("q1", "?", DecisionKind.SingleChoice, new DecisionOption[] { new("a", "A"), new("b", "B") }, new[] { "a" }, 5, "ok", "no"),
        new DecisionPoint("q2", "?", DecisionKind.SingleChoice, new DecisionOption[] { new("a", "A"), new("b", "B") }, new[] { "a" }, 5, "ok", "no"),
    }, completionBonus: 0);

    [Fact]
    public void The_server_times_a_challenge_from_start_to_last_answer()
    {
        var activity = TwoQuestions();
        var t0 = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        var attempt = AttemptSession.Start(LearnerId.New(), activity, t0, AttemptMode.Challenge);

        attempt.Answer(activity, "q1", new LearnerChoice(new[] { "a" }), DecisionScorer.Default, t0.AddSeconds(20));
        Assert.Null(attempt.ChallengeResultFor(activity));    // not finished yet
        attempt.Answer(activity, "q2", new LearnerChoice(new[] { "a" }), DecisionScorer.Default, t0.AddSeconds(55));

        var result = attempt.ChallengeResultFor(activity)!;
        Assert.Equal((ChallengeMedal.Silver, 55.0, 10), (result.Medal, result.Elapsed.TotalSeconds, result.Score));
    }

    [Fact]
    public void Practice_attempts_have_no_challenge_result()
    {
        var activity = TwoQuestions();
        var t0 = DateTime.UtcNow;
        var attempt = AttemptSession.Start(LearnerId.New(), activity, t0);
        attempt.Answer(activity, "q1", new LearnerChoice(new[] { "a" }), DecisionScorer.Default, t0);
        attempt.Answer(activity, "q2", new LearnerChoice(new[] { "a" }), DecisionScorer.Default, t0);

        Assert.True(attempt.IsCompleted);
        Assert.Null(attempt.ChallengeResultFor(activity));
    }
}

public class GoalTests
{
    private static readonly DateTime T0 = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly string[] Codes = { "crop-a", "crop-b", "poultry-a" };

    private static LearnerFacts Facts(int level = 1) => new(
        new[]
        {
            new CompletedActivity("crop-a", 10, 10, ChallengeMedal.Silver, T0.AddDays(-1)),   // before the mission
            new CompletedActivity("crop-a", 6, 10, ChallengeMedal.None, T0.AddDays(1)),
            new CompletedActivity("crop-b", 8, 8, ChallengeMedal.Gold, T0.AddDays(2)),
        },
        new[] { new HarvestFact("pechay", 5, T0.AddDays(-2)), new HarvestFact("tomato", 3, T0.AddDays(1)) },
        new[] { new EggFact(2, T0.AddDays(1)), new EggFact(3, T0.AddDays(2)) },
        new[] { T0.AddDays(3) },
        level);

    private static int Current(Goal goal, DateTime since, int level = 1) =>
        GoalEvaluator.Measure(goal, Facts(level), since, Codes).Current;

    [Fact]
    public void Only_work_since_the_start_counts()
    {
        Assert.Equal(2, Current(Goal.Activity("crop-a", 5), DateTime.MinValue));
        Assert.Equal(1, Current(Goal.Activity("crop-a", 5), T0));
        Assert.Equal(2, Current(Goal.Activity(null, 5), T0));            // any activity
        Assert.Equal(1, Current(Goal.Harvest(5), T0));
        Assert.Equal(1, Current(Goal.Harvest(5, "tomato"), T0));
        Assert.Equal(5, Current(Goal.Eggs(9), T0));
    }

    [Fact]
    public void Group_perfect_medal_mission_and_level_goals_are_measured()
    {
        var group = GoalEvaluator.Measure(new Goal(GoalKind.CompleteActivityGroup, "crop-", 1), Facts(), T0, Codes);
        Assert.Equal((2, 2, true), (group.Current, group.Target, group.IsDone));

        Assert.Equal(1, Current(new Goal(GoalKind.PerfectActivity, null, 3), T0));          // the earlier perfect one doesn't count
        Assert.Equal(2, Current(new Goal(GoalKind.EarnChallengeMedal, "Silver", 3), DateTime.MinValue));   // silver or better
        Assert.Equal(1, Current(new Goal(GoalKind.EarnChallengeMedal, "Gold", 3), DateTime.MinValue));
        Assert.Equal(1, Current(new Goal(GoalKind.CompleteMissions, null, 1), T0));
        Assert.False(GoalEvaluator.Measure(Goal.Level(3), Facts(2), T0, Codes).IsDone);
        Assert.True(GoalEvaluator.Measure(Goal.Level(3), Facts(3), T0, Codes).IsDone);
    }

    [Fact]
    public void Progress_is_capped_at_the_target() =>
        Assert.Equal(3, Current(Goal.Eggs(3), T0));

    [Fact]
    public void Goals_validate_their_shape()
    {
        Assert.Throws<DomainException>(() => new Goal(GoalKind.CollectEggs, null, 0));
        Assert.Throws<DomainException>(() => new Goal(GoalKind.CompleteActivityGroup, null, 1));
        Assert.Throws<DomainException>(() => new Goal(GoalKind.EarnChallengeMedal, "Platinum", 1));
    }
}

public class MissionTests
{
    private static readonly DateTime Now = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    private static Mission Assign(IReadOnlyList<Goal>? goals = null, int points = 10, DateTime? due = null) =>
        Mission.Assign(SectionId.New(), TeacherId.New(), "Water wise", null, goals ?? new[] { Goal.Eggs(2) }, points, due, Now);

    [Fact]
    public void A_mission_needs_valid_goals_points_and_due_date()
    {
        Assert.Throws<DomainException>(() => Assign(goals: Array.Empty<Goal>()));
        Assert.Throws<DomainException>(() => Assign(goals: new[] { Goal.Eggs(2), Goal.Eggs(2) }));
        Assert.Throws<DomainException>(() => Assign(points: Mission.MaxRewardPoints + 1));
        Assert.Throws<DomainException>(() => Assign(due: Now.AddMinutes(-1)));
    }

    [Fact]
    public void A_mission_is_open_until_due_or_closed()
    {
        var m = Assign(due: Now.AddDays(1));
        Assert.True(m.IsOpenAt(Now.AddDays(1)));
        Assert.False(m.IsOpenAt(Now.AddDays(1).AddSeconds(1)));

        var open = Assign();
        open.Close(Now.AddHours(1));
        Assert.False(open.IsOpenAt(Now.AddHours(2)));
        Assert.Throws<DomainException>(() => open.Close(Now.AddHours(2)));
    }
}

public class LevelBoundaryTests
{
    // The same thresholds as the game (25 / 60 / 120 / 200 / 300).
    private static readonly LevelTable Table = new(new LevelDefinition[]
    {
        new(1, "Seedling", 0), new(2, "Sprout", 25), new(3, "Young Farmer", 60), new(4, "Farmer", 120),
        new(5, "Skilled Farmer", 200), new(6, "Master Farmer", 300)
    });

    [Theory]
    [InlineData(0, 1)] [InlineData(24, 1)] [InlineData(25, 2)] [InlineData(59, 2)] [InlineData(60, 3)]
    [InlineData(119, 3)] [InlineData(120, 4)] [InlineData(199, 4)] [InlineData(200, 5)] [InlineData(299, 5)]
    [InlineData(300, 6)] [InlineData(5000, 6)]
    public void Levels_change_exactly_at_their_thresholds(int points, int level) =>
        Assert.Equal(level, Table.StandingFor(points).Level.Number);
}
