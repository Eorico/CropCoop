using Application.Features.Reporting.Common;
using Domain.Identity.ValueObjects;
using Domain.Learning.ValueObjects;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoProgressTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoProgressTests(MongoFixture mongo) => _mongo = mongo;

    private static LearnerProgress Make(LearnerId learner, SectionId section, long generation, int attempts) => new(
        learner, section, "Ana", generation,
        Enumerable.Range(0, attempts).Select(i => new ActivityProgress($"act-{i}", 1, 8, 8, 10, 3, 1, ChallengeMedal.Silver, Now)).ToList(),
        new[] { new AttemptSummary(Guid.NewGuid(), "act-0", AttemptMode.Challenge, 8, 10, ChallengeMedal.Silver, 42.5,
            new[] { new AnswerOutcome("q1", true, 5), new AnswerOutcome("q2", false, 0) }, Now) },
        new[] { new CompletedMission(Guid.NewGuid(), Now, 10) },
        new[] { new EarnedBadge("first-lesson", Now) },
        Now, Now);

    [MongoFact]
    public async Task The_projection_round_trips_and_only_newer_generations_replace_it()
    {
        var repo = new LearnerProgressRepository(_mongo.Context);
        var learner = LearnerId.New();
        var section = SectionId.New();

        await repo.SaveAsync(Make(learner, section, generation: 2, attempts: 2), default);
        await repo.SaveAsync(Make(learner, section, generation: 1, attempts: 1), default);   // older: ignored
        var kept = (await repo.GetAsync(learner, default))!;
        await repo.SaveAsync(Make(learner, section, generation: 3, attempts: 3), default);   // newer: replaces

        Assert.Equal((2L, 2), (kept.Generation, kept.Activities.Count));
        var attempt = kept.RecentAttempts.Single();
        Assert.Equal((AttemptMode.Challenge, ChallengeMedal.Silver, 42.5, false), (attempt.Mode, attempt.Medal, attempt.ElapsedSeconds!.Value, attempt.Answers[1].IsCorrect));
        Assert.Equal((75, "first-lesson"), (kept.AccuracyPercent!.Value, kept.Badges.Single().Code));
        Assert.Equal(3, Assert.Single(await repo.ListBySectionAsync(section, default)).Activities.Count);
    }
}
