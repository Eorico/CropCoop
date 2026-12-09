using Application.Abstractions.Persistence;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Domain.Missions.Entities;
using Domain.Progression.ValueObjects;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoMissionTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoMissionTests(MongoFixture mongo) => _mongo = mongo;

    [MongoFact]
    public async Task Missions_round_trip_and_stale_copies_conflict()
    {
        var repo = new MissionRepository(_mongo.Context);
        var section = SectionId.New();
        var mission = Mission.Assign(section, TeacherId.New(), "Eggs", "Collect some.",
            new[] { Goal.Eggs(3), new Goal(GoalKind.CompleteActivityGroup, "poultry-", 1) }, 10, Now.AddDays(7), Now);
        await repo.AddAsync(mission, default);

        var a = (await repo.GetByIdAsync(mission.Id, default))!;
        var b = (await repo.GetByIdAsync(mission.Id, default))!;
        a.Close(Now.AddHours(1));
        await repo.UpdateAsync(a, default);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
        var loaded = Assert.Single(await repo.ListBySectionAsync(section, default));
        Assert.Equal(mission.Goals, loaded.Goals);
        Assert.Equal((Now.AddDays(7), Now.AddHours(1)), (loaded.DueAtUtc!.Value, loaded.ClosedAtUtc!.Value));
    }

    [MongoFact]
    public async Task A_mission_is_completed_and_a_badge_earned_once_per_learner()
    {
        var completions = new MissionCompletionRepository(_mongo.Context);
        var badges = new LearnerBadgeRepository(_mongo.Context);
        var learner = LearnerId.New();
        var missionId = Domain.Missions.ValueObjects.MissionId.New();

        await completions.AddAsync(new MissionCompletion(missionId, learner, Now, 10), default);
        await badges.AddAsync(new LearnerBadge(learner, "first-lesson", Now), default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => completions.AddAsync(new MissionCompletion(missionId, learner, Now.AddMinutes(1), 10), default));
        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => badges.AddAsync(new LearnerBadge(learner, "first-lesson", Now.AddMinutes(1)), default));
        Assert.Equal(10, (await completions.GetAsync(missionId, learner, default))!.PointsAwarded);
        Assert.Single(await completions.ListByMissionAsync(missionId, default));
        Assert.Single(await badges.ListAsync(learner, default));
    }

    [MongoFact]
    public async Task Finished_attempts_are_listed_in_order_with_their_mode()
    {
        var repo = new AttemptSessionRepository(_mongo.Context);
        var activity = new StaticActivityCatalog().Find("crop-watering")!;
        var learner = LearnerId.New();

        var started = AttemptSession.Start(learner, activity, Now, AttemptMode.Challenge);
        await repo.AddAsync(started, default);
        var challenge = (await repo.GetByIdAsync(started.Id, default))!;
        var t = Now;
        foreach (var d in activity.DecisionPoints)
        {
            t = t.AddSeconds(5);
            challenge.Answer(activity, d.Id, new LearnerChoice(d.AnswerKey.ToList()), DecisionScorer.Default, t);
        }
        await repo.UpdateAsync(challenge, default);
        await repo.AddAsync(AttemptSession.Start(learner, activity, Now.AddHours(1)), default);   // still open: not listed

        var done = Assert.Single(await repo.ListCompletedAsync(learner, default));
        Assert.Equal(AttemptMode.Challenge, done.Mode);
        Assert.NotNull(done.ChallengeResultFor(activity));
    }
}

public class BadgeCatalogTests
{
    [Fact]
    public void Every_badge_goal_points_at_real_content()
    {
        var activities = new StaticActivityCatalog().All.Select(a => a.Code).ToList();
        var badges = new StaticBadgeCatalog().All;

        Assert.Equal(badges.Count, badges.Select(b => b.Code).Distinct().Count());
        Assert.All(badges.SelectMany(b => b.Goals), g =>
        {
            if (g.Kind == GoalKind.CompleteActivityGroup) Assert.Contains(activities, c => c.StartsWith(g.Code!));
            if (g.Kind is GoalKind.CompleteActivity or GoalKind.PerfectActivity && g.Code is not null) Assert.Contains(g.Code, activities);
        });
        Assert.All(new StaticActivityCatalog().All, a => Assert.True(a.ChallengeTargets.Gold > TimeSpan.Zero));
    }

    [Theory]
    [InlineData(24, 1)] [InlineData(25, 2)] [InlineData(60, 3)] [InlineData(119, 3)] [InlineData(300, 6)]
    public void The_game_levels_change_at_their_thresholds(int points, int level) =>
        Assert.Equal(level, new StaticProgressionCatalog().Levels.StandingFor(points).Level.Number);
}
