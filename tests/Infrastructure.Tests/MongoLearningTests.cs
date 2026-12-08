using Application.Abstractions.Persistence;
using Domain.Gamification.ValueObjects;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.Rules;
using Domain.Learning.ValueObjects;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Repositories;

namespace Infrastructure.Tests;

public class MongoLearningTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Activity Watering = new StaticActivityCatalog().Find("crop-watering")!;
    private readonly MongoFixture _mongo;
    public MongoLearningTests(MongoFixture mongo) => _mongo = mongo;

    [MongoFact]
    public async Task Attempt_round_trips_with_its_answers()
    {
        var repo = new AttemptSessionRepository(_mongo.Context);
        var attempt = AttemptSession.Start(LearnerId.New(), Watering, Now);
        await repo.AddAsync(attempt, default);

        var loaded = (await repo.GetByIdAsync(attempt.Id, default))!;
        loaded.Answer(Watering, "wilting-dry", new LearnerChoice(new[] { "deep" }), DecisionScorer.Default, Now.AddSeconds(12));
        await repo.UpdateAsync(loaded, default);
        var reloaded = (await repo.GetByIdAsync(attempt.Id, default))!;

        var answer = Assert.Single(reloaded.Responses);
        Assert.Equal(loaded.Responses[0], answer with { OptionIds = loaded.Responses[0].OptionIds });
        Assert.Equal(new[] { "deep" }, answer.OptionIds);
        Assert.Equal(TimeSpan.FromSeconds(12), answer.Elapsed);
        Assert.Equal(2, reloaded.Version);
        Assert.Equal(attempt.Id, (await repo.FindOpenAsync(attempt.LearnerId, Watering.Code, default))!.Id);
    }

    [MongoFact]
    public async Task Only_one_open_attempt_per_activity_and_stale_copies_conflict()
    {
        var repo = new AttemptSessionRepository(_mongo.Context);
        var learner = LearnerId.New();
        var attempt = AttemptSession.Start(learner, Watering, Now);
        await repo.AddAsync(attempt, default);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => repo.AddAsync(AttemptSession.Start(learner, Watering, Now), default));

        var a = (await repo.GetByIdAsync(attempt.Id, default))!;
        var b = (await repo.GetByIdAsync(attempt.Id, default))!;
        a.Answer(Watering, "best-time", new LearnerChoice(new[] { "morning" }), DecisionScorer.Default, Now);
        await repo.UpdateAsync(a, default);
        b.Answer(Watering, "best-time", new LearnerChoice(new[] { "noon" }), DecisionScorer.Default, Now);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => repo.UpdateAsync(b, default));
    }

    [MongoFact]
    public async Task Ledger_pays_each_source_once_and_adds_to_the_balance()
    {
        var learners = new LearnerRepository(_mongo.Context);
        var learner = Learner.Register("Juan", SectionId.New(), Email.Create($"l-{Guid.NewGuid():N}@example.com"), "h");
        await learners.AddAsync(learner, default);
        var ledger = new PointsLedger(_mongo.Context);
        var award = new PointAward(learner.Id, 5, $"test:{Guid.NewGuid()}", "test", Now);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ledger.AwardAsync(award, default)));
        await ledger.AwardAsync(new PointAward(learner.Id, 3, $"test:{Guid.NewGuid()}", "other", Now), default);

        var other = await ledger.AwardAsync(new PointAward(learner.Id, 5, award.SourceKey, "test", Now, origin: "other"), default);

        Assert.All(results, Assert.True);      // every retry of the same award reports "paid"...
        Assert.False(other);                   // ...a different origin does not
        Assert.Equal(8, (await learners.GetByIdAsync(learner.Id, default))!.Points);   // ...and it was paid once
    }
}

public class ActivityCatalogTests
{
    [Fact]
    public void Starter_activities_load_and_cover_every_decision_kind()
    {
        var catalog = new StaticActivityCatalog();

        Assert.NotEmpty(catalog.All);
        Assert.Equal(Enum.GetValues<DecisionKind>().ToHashSet(),
            catalog.All.SelectMany(a => a.DecisionPoints).Select(d => d.Kind).ToHashSet());
        Assert.NotNull(catalog.Find(" CROP-WATERING "));
    }
}
