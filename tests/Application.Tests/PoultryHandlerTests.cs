using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Poultry.Commands.Chickens;
using Application.Features.Poultry.Commands.CoopCare;
using Application.Features.Poultry.Common;
using Application.Features.Poultry.DTOs;
using Application.Features.Poultry.Queries;
using Domain.Common;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;
using TestSupport;

namespace Application.Tests;

public class PoultryHandlerTests
{
    private readonly InMemoryLearnerRepository _learners = new();
    private readonly InMemoryPointsLedger _ledger;
    private readonly InMemoryCoopRepository _coops = new();
    private readonly InMemoryChickenRepository _chickens = new();
    private readonly InMemoryInventoryRepository _inventories = new();
    private readonly TestBreedCatalog _breeds = new();
    private readonly TestItemCatalog _items = new();
    private readonly FixedWeather _weather = new();
    private readonly ManualClock _clock = new();
    private readonly LearnerId _learnerId;

    public PoultryHandlerTests()
    {
        _ledger = new InMemoryPointsLedger(_learners);
        var learner = Learner.Register("Ana", SectionId.New(), Email.Create("ana@example.com"), "h");
        _learners.Items.Add(learner);
        _learnerId = learner.Id;
    }

    private FakeCurrentUser User(LearnerId? id = null) =>
        new() { UserId = (id ?? _learnerId).Value, Role = nameof(Role.Learner), IsAuthenticated = true };

    private ProgressionService Progression => new(_ledger, new TestProgressionCatalog());
    private InventoryService Inventory => new(_inventories, _items, _clock);
    private CoopView View => new(_chickens, _breeds, _weather);
    private ChickenAccess Access(LearnerId? id = null) => new(_chickens, _breeds, User(id));
    private void Hours(double h) => _clock.Advance(TimeSpan.FromHours(h));
    private async Task<int> Have(string item) => (await Inventory.GetOrCreateAsync(_learnerId, default)).QuantityOf(item);

    // TestProgressionCatalog: level 2 at 10 points (the coop needs level 2).
    private async Task<CoopBuiltResponse> ReadyCoopAsync()
    {
        await _ledger.GiveAsync(_learnerId, 10);
        return (await Build()).Value;
    }

    private Task<Result<CoopBuiltResponse>> Build(LearnerId? id = null) =>
        new BuildCoopCommandHandler(_coops, Progression, Inventory, View, User(id), _clock).Handle(new BuildCoopCommand(), default);

    private Task<Result<ChickenResponse>> Acquire(string breed = "hen", LearnerId? id = null) =>
        new AcquireChickenCommandHandler(_coops, _chickens, _breeds, Progression, _weather, User(id), _clock)
            .Handle(new AcquireChickenCommand(breed, null), default);

    private Task<Result<PoultryCareResponse>> Feed(Guid id, string feed, LearnerId? who = null) =>
        new FeedChickenCommandHandler(Access(who), _chickens, _items, Inventory, _weather, _ledger, _clock)
            .Handle(new FeedChickenCommand(id, feed), default);

    private Task<Result<PoultryCareResponse>> Water(Guid id) =>
        new WaterChickenCommandHandler(Access(), _chickens, _weather, _ledger, _clock).Handle(new WaterChickenCommand(id), default);

    private Task<Result<CollectEggsResponse>> Collect(Guid id) =>
        new CollectEggsCommandHandler(Access(), _chickens, Inventory, _weather, _ledger, _clock)
            .Handle(new CollectEggsCommand(id), default);

    private Task<Result<FeedRationResponse>> Ration() =>
        new ClaimFeedRationCommandHandler(_coops, _chickens, _breeds, Inventory, User(), _clock)
            .Handle(new ClaimFeedRationCommand(), default);

    [Fact]
    public async Task The_coop_needs_level_two_is_built_once_and_brings_starter_feed_once()
    {
        var early = await Build();
        await _ledger.GiveAsync(_learnerId, 10);
        var built = await Build();
        var again = await Build();

        Assert.Equal("Progression.LevelLocked", early.Error.Code);
        Assert.Equal(2, built.Value.Items.Count);
        Assert.Equal("Poultry.CoopAlreadyExists", again.Error.Code);
        Assert.Equal((10, 6), (await Have("feed-starter"), await Have("feed-layer")));
        Assert.Equal(1, _coops.Count);
    }

    [Fact]
    public async Task A_full_coop_takes_no_more_birds_even_in_parallel()
    {
        await ReadyCoopAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 7).Select(_ => Task.Run(() => Acquire())));

        Assert.Equal(4, results.Count(r => r.IsSuccess));
        Assert.All(results.Where(r => r.IsFailure), r => Assert.Equal("Poultry.CoopFull", r.Error.Code));
        Assert.Equal(4, _chickens.Count);
        Assert.Equal(4, (await _coops.GetByOwnerAsync(_learnerId, default))!.ChickenIds.Count);
    }

    [Fact]
    public async Task Breeds_can_be_level_gated_and_need_a_coop()
    {
        Assert.Equal("Poultry.CoopNotFound", (await Acquire()).Error.Code);
        await _ledger.GiveAsync(_learnerId, 9);
        Assert.Equal("Progression.LevelLocked", (await Acquire("fancy")).Error.Code);
        Assert.Equal("Poultry.UnknownBreed", (await Acquire("dodo")).Error.Code);
    }

    [Fact]
    public async Task Feeding_uses_the_chosen_feed_and_is_judged()
    {
        await ReadyCoopAsync();
        var chick = (await Acquire()).Value;
        Hours(12);   // hungry, and (laying from 10h) a layer now

        var wrong = (await Feed(chick.Id, "feed-starter")).Value;
        var right = (await Feed(chick.Id, "feed-layer")).Value;

        Assert.False(wrong.IsCorrect);
        Assert.Equal("WrongFeedForStage", wrong.Verdict);
        Assert.True(right.IsCorrect);
        Assert.Equal(PoultryRules.CorrectCarePoints, right.PointsAwarded);
        Assert.Equal((10 - 1, 6 - 1), (await Have("feed-starter"), await Have("feed-layer")));
        Assert.Equal("Poultry.NotFeed", (await Feed(chick.Id, "seed-pechay")).Error.Code);
    }

    [Fact]
    public async Task Feeding_stops_when_the_feed_runs_out()
    {
        await ReadyCoopAsync();
        var chick = (await Acquire()).Value;
        await Inventory.ApplyAsync(_learnerId, "test:use-all", new[] { ("feed-starter", -10) }, default);

        var result = await Feed(chick.Id, "feed-starter");

        Assert.Equal("Inventory.InsufficientItems", result.Error.Code);
        Assert.Empty((await _chickens.GetByIdAsync(new(chick.Id), default))!.CareLog);
    }

    [Fact]
    public async Task Someone_elses_bird_is_not_found()
    {
        await ReadyCoopAsync();
        var chick = (await Acquire()).Value;
        var stranger = LearnerId.New();

        Assert.Equal("Poultry.ChickenNotFound", (await Feed(chick.Id, "feed-starter", stranger)).Error.Code);
        Assert.Equal("Poultry.ChickenNotFound",
            (await new GetChickenQueryHandler(Access(stranger), _weather, _clock).Handle(new GetChickenQuery(chick.Id), default)).Error.Code);
    }

    [Fact]
    public async Task Eggs_come_only_when_rules_are_met_and_are_credited_once()
    {
        await ReadyCoopAsync();
        var hen = (await Acquire()).Value;

        Assert.Equal("Poultry.NoEggs", (await Collect(hen.Id)).Error.Code);   // a chick lays nothing

        Hours(7);  await Feed(hen.Id, "feed-starter"); await Water(hen.Id);   // fed until 19h, watered until 15h
        Hours(7);                                            // 14h: laying since 10h = one egg
        var first = (await Collect(hen.Id)).Value;
        var again = await Collect(hen.Id);

        Assert.Equal(1, first.Eggs);
        Assert.Equal(1, first.PointsAwarded);
        Assert.Equal("Poultry.NoEggs", again.Error.Code);
        Assert.Equal(1, await Have("egg"));
        Assert.Equal(1, Assert.Single(first.Items).QuantityAfter);
    }

    [Fact]
    public async Task Parallel_collections_credit_the_eggs_once()
    {
        await ReadyCoopAsync();
        var hen = (await Acquire()).Value;
        Hours(7); await Feed(hen.Id, "feed-starter"); await Water(hen.Id);
        Hours(8);                                            // 15h: one egg (laying stopped when water ran out)

        // Losers either find no eggs left or hit the bird's version check (409 through the API).
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            try { return (await Collect(hen.Id)).IsSuccess ? "collected" : "no-eggs"; }
            catch (Application.Abstractions.Persistence.ConcurrencyConflictException) { return "conflict"; }
        })));

        Assert.Equal(1, await Have("egg"));
        Assert.Single(results, r => r == "collected");
        Assert.Equal(10 + 1, _ledger.TotalFor(_learnerId));   // 10 to start, 1 for the egg (early care earns nothing)
        Assert.Equal(1, (await _chickens.GetByIdAsync(new(hen.Id), default))!.EggsCollected);
    }

    [Fact]
    public async Task The_daily_ration_matches_the_flock_and_comes_once_a_day()
    {
        await ReadyCoopAsync();
        Assert.Equal("Poultry.EmptyCoop", (await Ration()).Error.Code);
        await Acquire();
        await Acquire();

        var first = (await Ration()).Value;
        var retry = (await Ration()).Value;
        Hours(24);
        var tomorrow = (await Ration()).Value;

        Assert.Equal(2 * TestBreedCatalog.Hen.ServingsPerDay, Assert.Single(first.Items).Change);
        Assert.True(retry.AlreadyClaimedToday);
        Assert.Empty(retry.Items);
        Assert.False(tomorrow.AlreadyClaimedToday);
        Assert.Equal("feed-layer", Assert.Single(tomorrow.Items).Code);   // they are layers by now
    }

    [Fact]
    public async Task The_coop_view_shows_each_bird()
    {
        await ReadyCoopAsync();
        await Acquire();
        Hours(49);

        var coop = (await new GetMyCoopQueryHandler(_coops, View, User(), _clock).Handle(new GetMyCoopQuery(), default)).Value;
        var clean = (await new CleanCoopCommandHandler(_coops, _ledger, User(), _clock).Handle(new CleanCoopCommand(), default)).Value;

        Assert.Equal("Dirty", coop.Cleanliness);
        var bird = Assert.Single(coop.Chickens);
        Assert.Equal(("Layer", "Starving", "feed-layer"), (bird.Stage, bird.FeedState, bird.RightFeed));
        Assert.True(clean.IsCorrect);
    }
}
