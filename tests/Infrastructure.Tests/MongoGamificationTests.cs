using Application.Abstractions.Persistence;
using Domain.Gamification.Entities;
using Domain.Gamification.ValueObjects;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using Infrastructure.Catalog;
using Infrastructure.Persistence.MongoDB.Context;
using Infrastructure.Persistence.MongoDB.Documents;
using Infrastructure.Persistence.MongoDB.Repositories;
using MongoDB.Driver;

namespace Infrastructure.Tests;

public class MongoGamificationTests : IClassFixture<MongoFixture>
{
    private static readonly DateTime Now = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private readonly MongoFixture _mongo;
    public MongoGamificationTests(MongoFixture mongo) => _mongo = mongo;

    private IMongoCollection<PointsLedgerEntryDocument> Entries =>
        _mongo.Context.Database.GetCollection<PointsLedgerEntryDocument>(Collections.PointsLedger);

    private async Task<Learner> NewLearnerAsync()
    {
        var learner = Learner.Register("Juan", SectionId.New(), Email.Create($"l-{Guid.NewGuid():N}@example.com"), "h");
        await new LearnerRepository(_mongo.Context).AddAsync(learner, default);
        return learner;
    }

    private async Task<int> BalanceAsync(LearnerId id) =>
        (await new LearnerRepository(_mongo.Context).GetByIdAsync(id, default))!.Points;

    private PointsLedgerEntryDocument Entry(LearnerId id, int amount, bool? applied) => new()
    {
        Id = Guid.NewGuid(), LearnerId = id.Value, Amount = amount, SourceKey = $"test:{Guid.NewGuid()}",
        Reason = "test", Origin = "o", AtUtc = Now, Applied = applied
    };

    [MongoFact]
    public async Task An_award_cut_short_after_the_entry_is_finished_by_settle_once()
    {
        var learner = await NewLearnerAsync();
        var ledger = new PointsLedger(_mongo.Context);
        await ledger.AwardAsync(new PointAward(learner.Id, 4, $"test:{Guid.NewGuid()}", "ok", Now), default);
        await Entries.InsertOneAsync(Entry(learner.Id, 6, applied: false));   // the crash: entry written, balance not

        Assert.Equal(4, await BalanceAsync(learner.Id));
        Assert.Equal(10, await ledger.SettleAsync(learner.Id, default));
        Assert.Equal(10, await ledger.SettleAsync(learner.Id, default));
        Assert.Equal(10, await BalanceAsync(learner.Id));
        Assert.Equal(0, await Entries.CountDocumentsAsync(d => d.LearnerId == learner.Id.Value && d.Applied == false));
    }

    [MongoFact]
    public async Task An_award_cut_short_after_the_balance_is_not_counted_twice()
    {
        var learner = await NewLearnerAsync();
        var ledger = new PointsLedger(_mongo.Context);
        var entry = Entry(learner.Id, 7, applied: false);
        await Entries.InsertOneAsync(entry);
        // The crash: balance updated, entry not yet marked applied.
        await _mongo.Context.Database.GetCollection<LearnerDocument>(Collections.Learners).UpdateOneAsync(
            d => d.Id == learner.Id.Value,
            Builders<LearnerDocument>.Update.Inc(d => d.Points, 7).Push(d => d.RecentAwards, entry.Id.ToString()));

        Assert.Equal(7, await ledger.SettleAsync(learner.Id, default));
        Assert.Equal(7, await BalanceAsync(learner.Id));
    }

    [MongoFact]
    public async Task Entries_from_before_the_applied_flag_are_not_paid_again()
    {
        var learner = await NewLearnerAsync();
        var ledger = new PointsLedger(_mongo.Context);
        await Entries.InsertOneAsync(Entry(learner.Id, 5, applied: null));   // an old entry, already on the balance
        await _mongo.Context.Database.GetCollection<LearnerDocument>(Collections.Learners).UpdateOneAsync(
            d => d.Id == learner.Id.Value, Builders<LearnerDocument>.Update.Inc(d => d.Points, 5));

        Assert.Equal(5, await ledger.SettleAsync(learner.Id, default));
        Assert.Equal(5, await BalanceAsync(learner.Id));
    }

    [MongoFact]
    public async Task Parallel_awards_and_settles_keep_balance_equal_to_the_ledger()
    {
        var learner = await NewLearnerAsync();
        var ledger = new PointsLedger(_mongo.Context);
        var keys = Enumerable.Range(0, 10).Select(i => $"test:{Guid.NewGuid()}").ToList();

        var work = keys.SelectMany(k => new Task[]
        {
            ledger.AwardAsync(new PointAward(learner.Id, 3, k, "x", Now), default),
            ledger.AwardAsync(new PointAward(learner.Id, 3, k, "x", Now), default),   // duplicate
            ledger.SettleAsync(learner.Id, default)
        });
        await Task.WhenAll(work);

        Assert.Equal(30, await ledger.SettleAsync(learner.Id, default));
        Assert.Equal(30, await BalanceAsync(learner.Id));
    }

    [MongoFact]
    public async Task History_is_newest_first_and_paged()
    {
        var learner = await NewLearnerAsync();
        var ledger = new PointsLedger(_mongo.Context);
        for (var i = 1; i <= 3; i++)
            await ledger.AwardAsync(new PointAward(learner.Id, i, $"test:{Guid.NewGuid()}", $"r{i}", Now.AddMinutes(i)), default);

        var first = await ledger.HistoryAsync(learner.Id, 1, 2, default);
        var second = await ledger.HistoryAsync(learner.Id, 2, 2, default);

        Assert.Equal(new[] { 3, 2 }, first.Entries.Select(e => e.Amount));
        Assert.Equal(3, first.TotalEntries);
        Assert.Equal("r1", Assert.Single(second.Entries).Reason);
    }

    [MongoFact]
    public async Task A_reward_is_claimed_once_per_learner()
    {
        var repo = new LearnerRewardRepository(_mongo.Context);
        var catalog = new StaticProgressionCatalog();
        var pack = catalog.FindReward("greens-seed-pack")!;
        var learner = LearnerId.New();
        var claim = LearnerReward.Claim(learner, pack, catalog.Levels.StandingFor(1000), Now);

        await repo.AddAsync(claim, default);
        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => repo.AddAsync(claim, default));
        await repo.MarkItemsDeliveredAsync(learner, pack.Code, default);

        var stored = Assert.Single(await repo.ListAsync(learner, default));
        Assert.True(stored.ItemsDelivered);
        Assert.Null(await repo.GetAsync(LearnerId.New(), pack.Code, default));
    }
}

public class ProgressionCatalogTests
{
    private readonly StaticProgressionCatalog _progression = new();

    [Fact]
    public void Reward_items_exist_and_rewards_fit_the_level_table()
    {
        var items = new StaticItemCatalog();
        Assert.All(_progression.Rewards, r =>
        {
            Assert.InRange(r.RequiredLevel, 1, _progression.Levels.MaxLevel);
            Assert.All(r.Items, i => Assert.NotNull(items.Find(i.ItemCode)));
        });
        Assert.Equal(_progression.Rewards.Count, _progression.Rewards.Select(r => r.Code).Distinct().Count());
    }

    [Fact]
    public void Every_gated_crop_and_activity_is_reachable()
    {
        var max = _progression.Levels.MaxLevel;
        Assert.All(new StaticCropCatalog().All, c => Assert.InRange(c.RequiredLevel, 1, max));
        Assert.All(new StaticActivityCatalog().All, a => Assert.InRange(a.RequiredLevel, 1, max));

        // A gated crop with no starter seeds must get seeds from a reward at or below its level.
        var items = new StaticItemCatalog();
        foreach (var crop in new StaticCropCatalog().All.Where(c => items.Find(c.SeedItemCode)!.StarterQuantity == 0))
            Assert.Contains(_progression.Rewards, r => r.RequiredLevel <= crop.RequiredLevel
                && r.Items.Any(i => i.ItemCode == crop.SeedItemCode));
    }
}
