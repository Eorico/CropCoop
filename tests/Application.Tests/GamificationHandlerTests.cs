using Application.Abstractions.Security;
using Application.Features.Gamification.Commands.ClaimReward;
using Application.Features.Gamification.Common;
using Application.Features.Gamification.Queries.GetMyPoints;
using Application.Features.Gamification.Queries.GetPointsHistory;
using Application.Features.Gamification.Queries.GetRewards;
using Application.Features.Inventory.Common;
using Domain.Common;
using Domain.Gamification.Entities;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class GamificationHandlerTests
{
    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly InMemoryLearnerRewardRepository _claims = new();
    private readonly InMemoryInventoryRepository _inventories = new();
    private readonly TestProgressionCatalog _catalog = new();
    private readonly ManualClock _clock = new();
    private readonly LearnerId _learnerId;

    public GamificationHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        var learner = Learner.Register("Ana", SectionId.New(), Email.Create("ana@example.com"), "h");
        _learners.Items.Add(learner);
        _learnerId = learner.Id;
    }

    private ICurrentUser User() => new FakeCurrentUser { UserId = _learnerId.Value, Role = nameof(Role.Learner), IsAuthenticated = true };
    private ProgressionService Progression => new(_ledger, _catalog);
    private InventoryService Inventory => new(_inventories, new TestItemCatalog(), _clock);

    private Task<Result<Features.Gamification.DTOs.ClaimRewardResponse>> Claim(string code) =>
        new ClaimRewardCommandHandler(_catalog, Progression, _claims, Inventory, User(), _clock)
            .Handle(new ClaimRewardCommand(code), default);

    private async Task<int> Seeds() => (await Inventory.GetOrCreateAsync(_learnerId, default)).QuantityOf("seed-pechay");

    [Fact]
    public async Task Points_and_level_come_from_the_ledger()
    {
        await _ledger.GiveAsync(_learnerId, 9);
        var before = await new GetMyPointsQueryHandler(Progression, User()).Handle(new GetMyPointsQuery(), default);
        await _ledger.GiveAsync(_learnerId, 1);
        var after = await new GetMyPointsQueryHandler(Progression, User()).Handle(new GetMyPointsQuery(), default);

        Assert.Equal((9, 1, 1), (before.Points, before.Standing.Level, before.Standing.PointsToNext));
        Assert.Equal((10, 2, 20), (after.Points, after.Standing.Level, after.Standing.PointsToNext));
    }

    [Fact]
    public async Task A_locked_reward_cannot_be_claimed()
    {
        var result = await Claim("seed-pack");

        Assert.Equal("Reward.Locked", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        Assert.Empty(await _claims.ListAsync(_learnerId, default));
        Assert.Equal("Reward.NotFound", (await Claim("nope")).Error.Code);
    }

    [Fact]
    public async Task A_resource_pack_is_claimed_and_delivered_once()
    {
        await _ledger.GiveAsync(_learnerId, 10);

        var first = (await Claim("seed-pack")).Value;
        var retry = (await Claim("seed-pack")).Value;

        Assert.False(first.IsReplay);
        Assert.Equal(3, Assert.Single(first.Items).Change);
        Assert.True(retry.IsReplay);
        Assert.Empty(retry.Items);
        Assert.Equal("Claimed", retry.Reward.Status);
        Assert.Equal(5 + 3, await Seeds());
        Assert.Equal(10, _ledger.TotalFor(_learnerId));   // claiming spends no points
    }

    [Fact]
    public async Task Parallel_claims_deliver_once()
    {
        await _ledger.GiveAsync(_learnerId, 10);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => Claim("seed-pack"))));

        Assert.All(results, r => Assert.True(r.IsSuccess));
        Assert.Single(results, r => !r.Value.IsReplay);
        Assert.Equal(5 + 3, await Seeds());
    }

    [Fact]
    public async Task A_claim_cut_short_before_delivery_is_finished_by_the_retry()
    {
        await _ledger.GiveAsync(_learnerId, 10);
        var standing = await Progression.StandingAsync(_learnerId, default);
        // As if the first request saved the claim and then died before delivering the items.
        await _claims.AddAsync(LearnerReward.Claim(_learnerId, _catalog.FindReward("seed-pack")!, standing, DateTime.UtcNow), default);

        var retry = (await Claim("seed-pack")).Value;
        var again = (await Claim("seed-pack")).Value;

        Assert.True(retry.IsReplay);
        Assert.Equal(3, Assert.Single(retry.Items).Change);
        Assert.Empty(again.Items);
        Assert.Equal(5 + 3, await Seeds());
        Assert.True((await _claims.GetAsync(_learnerId, "seed-pack", default))!.ItemsDelivered);
    }

    [Fact]
    public async Task Rewards_list_shows_each_status()
    {
        await _ledger.GiveAsync(_learnerId, 15);
        await Claim("sign");

        var list = await new GetRewardsQueryHandler(_catalog, Progression, _claims, User()).Handle(new GetRewardsQuery(), default);

        Assert.Equal("Claimed", list.Single(r => r.Code == "sign").Status);
        Assert.Equal("Available", list.Single(r => r.Code == "seed-pack").Status);
        Assert.Equal("Locked", list.Single(r => r.Code == "gold").Status);   // level 2 but needs 20 points
    }

    [Fact]
    public async Task History_lists_newest_first_in_pages()
    {
        for (var i = 1; i <= 5; i++) await _ledger.GiveAsync(_learnerId, i);

        var page = await new GetPointsHistoryQueryHandler(_ledger, User()).Handle(new GetPointsHistoryQuery(1, 2), default);
        var last = await new GetPointsHistoryQueryHandler(_ledger, User()).Handle(new GetPointsHistoryQuery(3, 2), default);

        Assert.Equal(new[] { 5, 4 }, page.Entries.Select(e => e.Amount));
        Assert.Equal(5, page.TotalEntries);
        Assert.Equal(1, Assert.Single(last.Entries).Amount);
    }

    [Fact]
    public async Task Level_gates_refuse_until_the_level_is_reached()
    {
        var locked = await Progression.RequireLevelAsync(_learnerId, 2, "Upo", default);
        await _ledger.GiveAsync(_learnerId, 10);
        var open = await Progression.RequireLevelAsync(_learnerId, 2, "Upo", default);

        Assert.Equal("Progression.LevelLocked", locked.Error.Code);
        Assert.Contains("level 2. You are level 1", locked.Error.Message);
        Assert.True(open.IsSuccess);
    }
}
