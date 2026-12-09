using Domain.Common;
using Domain.Crops.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Events;
using Domain.Poultry.ValueObjects;

namespace Domain.Poultry.Entities;

// One bird. Hunger, thirst, age and egg-laying are all worked out from trusted UTC timestamps.
//
// Laying: a hen builds up "lay time" only while she is a layer, fed and watered. Lay time banked
// so far is stored (LayBanked, up to LayAnchorUtc); every action that changes the rules (feed,
// water, collect) first banks the time up to now, so the count is exact between actions.
// Eggs ready = whole LayIntervals of lay time, at most the nest's capacity.
public sealed class Chicken : AggregateRoot<ChickenId>
{
    private readonly List<PoultryCareRecord> _careLog = new();
    private readonly List<EggCollection> _collectionLog = new();

    public LearnerId OwnerId { get; private set; }
    public CoopId CoopId { get; private set; }
    public string BreedCode { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public DateTime AcquiredAtUtc { get; private set; }
    public DateTime LastFedAtUtc { get; private set; }
    public DateTime LastWateredAtUtc { get; private set; }
    public TimeSpan LayBanked { get; private set; }
    public DateTime LayAnchorUtc { get; private set; }
    public int Collections { get; private set; }
    public int EggsCollected { get; private set; }
    public IReadOnlyList<PoultryCareRecord> CareLog => _careLog.AsReadOnly();
    public IReadOnlyList<EggCollection> CollectionLog => _collectionLog.AsReadOnly();

    public int Mistakes => _careLog.Count(c => !c.WasCorrect);

    private Chicken() { }

    // A new chick arrives fed and watered.
    public static Chicken Acquire(LearnerId ownerId, CoopId coopId, BreedDefinition breed, string? name, DateTime nowUtc)
    {
        if (ownerId.Value == Guid.Empty) throw new DomainException("A chicken needs an owner.");
        var chicken = new Chicken
        {
            Id = ChickenId.New(),
            OwnerId = ownerId,
            CoopId = coopId,
            BreedCode = breed.Code,
            Name = string.IsNullOrWhiteSpace(name) ? breed.Name : name.Trim(),
            AcquiredAtUtc = nowUtc,
            LastFedAtUtc = nowUtc,
            LastWateredAtUtc = nowUtc,
            LayBanked = TimeSpan.Zero,
            LayAnchorUtc = nowUtc
        };
        chicken.Raise(new ChickenAcquired(chicken.Id, ownerId, coopId, breed.Code));
        return chicken;
    }

    public static Chicken FromPersistence(ChickenId id, LearnerId ownerId, CoopId coopId, string breedCode, string name,
        DateTime acquiredAtUtc, DateTime lastFedAtUtc, DateTime lastWateredAtUtc, TimeSpan layBanked, DateTime layAnchorUtc,
        int collections, int eggsCollected, IEnumerable<PoultryCareRecord> careLog, long version,
        IEnumerable<EggCollection>? collectionLog = null)
    {
        var chicken = new Chicken
        {
            Id = id, OwnerId = ownerId, CoopId = coopId, BreedCode = breedCode, Name = name, AcquiredAtUtc = acquiredAtUtc,
            LastFedAtUtc = lastFedAtUtc, LastWateredAtUtc = lastWateredAtUtc, LayBanked = layBanked,
            LayAnchorUtc = layAnchorUtc, Collections = collections, EggsCollected = eggsCollected
        };
        chicken._careLog.AddRange(careLog);
        if (collectionLog is not null) chicken._collectionLog.AddRange(collectionLog);
        chicken.RestoreVersion(version);
        return chicken;
    }

    public bool IsOwnedBy(Guid learnerId) => OwnerId.Value == learnerId;

    // ---- Condition (derived) ----

    public LifeStage StageAt(DateTime nowUtc, BreedDefinition b) =>
        nowUtc - AcquiredAtUtc >= b.LayingAfter ? LifeStage.Layer : LifeStage.Chick;

    public DateTime LaysFromUtc(BreedDefinition b) => AcquiredAtUtc + b.LayingAfter;

    public string FeedItemFor(DateTime nowUtc, BreedDefinition b) =>
        StageAt(nowUtc, b) == LifeStage.Layer ? b.LayerFeedItemCode : b.ChickFeedItemCode;

    public FeedState FeedStateAt(DateTime nowUtc, BreedDefinition b)
    {
        var since = nowUtc - LastFedAtUtc;
        return since < b.FeedInterval ? FeedState.Fed : since < b.FeedInterval * 2 ? FeedState.Hungry : FeedState.Starving;
    }

    // Birds drink twice as fast on a hot day.
    public WaterState WaterStateAt(DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        var interval = WaterInterval(b, weather);
        var since = nowUtc - LastWateredAtUtc;
        return since < interval ? WaterState.Watered : since < interval * 2 ? WaterState.Thirsty : WaterState.Dehydrated;
    }

    public int EggsReadyAt(DateTime nowUtc, BreedDefinition b, WeatherReading weather) =>
        Math.Min(b.NestCapacity, (int)((LayBanked + LayTimeSince(LayAnchorUtc, nowUtc, b, weather)) / b.LayInterval));

    // When the next egg will be ready if nothing changes; null if she isn't laying now (or the nest is full).
    public DateTime? NextEggAtUtc(DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        if (EggsReadyAt(nowUtc, b, weather) >= b.NestCapacity) return null;
        var total = LayBanked + LayTimeSince(LayAnchorUtc, nowUtc, b, weather);
        var remaining = b.LayInterval - TimeSpan.FromTicks(total.Ticks % b.LayInterval.Ticks);
        var eggAt = Max(nowUtc, LaysFromUtc(b)) + remaining;
        return eggAt <= LayingStopsAt(b, weather) ? eggAt : null;
    }

    // ---- Care decisions ----

    // The right feed for her age, when she is hungry. The wrong feed is used up but not eaten.
    public PoultryCareOutcome Feed(DateTime nowUtc, BreedDefinition b, WeatherReading weather, string feedItemCode)
    {
        Bank(nowUtc, b, weather);
        PoultryVerdict verdict;
        if (feedItemCode != FeedItemFor(nowUtc, b))
            verdict = PoultryVerdict.WrongFeedForStage;
        else
        {
            verdict = FeedStateAt(nowUtc, b) switch
            {
                FeedState.Starving => PoultryVerdict.FedStarvingBird,
                FeedState.Hungry => PoultryVerdict.FedHungryBird,
                _ => PoultryVerdict.FedTooSoon
            };
            LastFedAtUtc = nowUtc;
        }
        var correct = verdict is PoultryVerdict.FedHungryBird or PoultryVerdict.FedStarvingBird;
        return Record(PoultryCareAction.Feed, verdict, correct, nowUtc);
    }

    public PoultryCareOutcome Water(DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        Bank(nowUtc, b, weather);
        var verdict = WaterStateAt(nowUtc, b, weather) switch
        {
            WaterState.Dehydrated => PoultryVerdict.RescuedDehydratedBird,
            WaterState.Thirsty => PoultryVerdict.WateredThirstyBird,
            _ => PoultryVerdict.WateredTooSoon
        };
        LastWateredAtUtc = nowUtc;
        var correct = verdict != PoultryVerdict.WateredTooSoon;
        return Record(PoultryCareAction.Water, verdict, correct, nowUtc);
    }

    // ---- Production ----

    // Takes every ready egg. Lay time that didn't fit in a full nest is lost, as in a real coop.
    public int CollectEggs(DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        Bank(nowUtc, b, weather);
        var eggs = Math.Min(b.NestCapacity, (int)(LayBanked / b.LayInterval));
        if (eggs == 0) throw new DomainException("There are no eggs to collect yet.");

        LayBanked = TimeSpan.FromTicks(LayBanked.Ticks % b.LayInterval.Ticks);
        Collections++;
        EggsCollected += eggs;
        _collectionLog.Add(new EggCollection(eggs, nowUtc));
        Raise(new EggsCollected(Id, OwnerId, eggs));
        return eggs;
    }

    // ---- helpers ----

    private static TimeSpan WaterInterval(BreedDefinition b, WeatherReading weather) =>
        weather.Today == Weather.Hot ? b.WaterInterval / 2 : b.WaterInterval;

    // She lays until the current feeding or watering runs out.
    private DateTime LayingStopsAt(BreedDefinition b, WeatherReading weather) =>
        Min(LastFedAtUtc + b.FeedInterval, LastWateredAtUtc + WaterInterval(b, weather));

    private TimeSpan LayTimeSince(DateTime fromUtc, DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        var start = Max(fromUtc, LaysFromUtc(b));
        var end = Min(nowUtc, LayingStopsAt(b, weather));
        return end > start ? end - start : TimeSpan.Zero;
    }

    // Lay time beyond a full nest is dropped here, so a long absence can't pile up eggs.
    private void Bank(DateTime nowUtc, BreedDefinition b, WeatherReading weather)
    {
        if (nowUtc < LayAnchorUtc) return;
        var banked = LayBanked + LayTimeSince(LayAnchorUtc, nowUtc, b, weather);
        var cap = b.LayInterval * b.NestCapacity;
        LayBanked = banked > cap ? cap : banked;
        LayAnchorUtc = nowUtc;
    }

    private PoultryCareOutcome Record(PoultryCareAction action, PoultryVerdict verdict, bool correct, DateTime nowUtc)
    {
        var outcome = new PoultryCareOutcome(action, verdict, correct);
        _careLog.Add(new PoultryCareRecord(action, verdict, correct, nowUtc));
        Raise(new PoultryCared(OwnerId, Id.Value, outcome));
        return outcome;
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
