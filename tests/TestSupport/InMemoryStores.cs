using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Catalog;
using Application.Abstractions.Services;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Farms.Entities;
using Domain.Gamification.ValueObjects;
using Domain.Gamification.Entities;
using Domain.Gamification.Rules;
using Domain.Inventory.Entities;
using Domain.Poultry.Entities;
using Domain.Inventory.ValueObjects;
using Domain.Learning.Entities;
using Domain.Learning.ValueObjects;
using Domain.Identity.Entities;
using Domain.Identity.ValueObjects;

namespace TestSupport;

// In-memory stand-ins for the MongoDB adapters. They honour the same contracts, including
// unique emails/join codes and single-use refresh tokens (Liskov: fakes behave like the real thing).
// Shared by Application.Tests and API.Tests (linked source file).

public sealed class InMemoryLearnerRepository : ILearnerRepository
{
    private readonly object _gate = new();
    public List<Learner> Items { get; } = new();

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.Any(l => l.Email.Value == email)); }
    public Task<Learner?> GetByEmailAsync(string email, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(l => l.Email.Value == email)); }
    public Task<Learner?> GetByIdAsync(LearnerId id, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(l => l.Id == id)); }

    public Task<IReadOnlyList<Learner>> ListBySectionAsync(SectionId sectionId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Learner>>(Items.Where(l => l.SectionId == sectionId).ToList());
    }

    public Task AddAsync(Learner learner, CancellationToken ct)
    {
        lock (_gate)
        {
            if (Items.Any(l => l.Email == learner.Email))
                throw new UniqueConstraintViolationException("An account with this email already exists.");
            Items.Add(learner);
        }
        return Task.CompletedTask;
    }
}

public sealed class InMemoryTeacherRepository : ITeacherRepository
{
    private readonly object _gate = new();
    public List<Teacher> Items { get; } = new();

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.Any(t => t.Email.Value == email)); }
    public Task<Teacher?> GetByEmailAsync(string email, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(t => t.Email.Value == email)); }
    public Task<Teacher?> GetByIdAsync(TeacherId id, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(t => t.Id == id)); }

    public Task AddAsync(Teacher teacher, CancellationToken ct)
    {
        lock (_gate)
        {
            if (Items.Any(t => t.Email == teacher.Email))
                throw new UniqueConstraintViolationException("An account with this email already exists.");
            Items.Add(teacher);
        }
        return Task.CompletedTask;
    }
}

public sealed class InMemorySectionRepository : ISectionRepository
{
    private readonly object _gate = new();
    public List<Section> Items { get; } = new();

    public Task<Section?> GetByIdAsync(SectionId id, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(s => s.Id == id)); }
    public Task<Section?> GetByJoinCodeAsync(JoinCode code, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.FirstOrDefault(s => s.JoinCode == code)); }
    public Task<bool> JoinCodeExistsAsync(JoinCode code, CancellationToken ct) { lock (_gate) return Task.FromResult(Items.Any(s => s.JoinCode == code)); }

    public Task<IReadOnlyList<Section>> ListByTeacherAsync(TeacherId teacherId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Section>>(Items.Where(s => s.TeacherId == teacherId).ToList());
    }

    public Task AddAsync(Section section, CancellationToken ct)
    {
        lock (_gate)
        {
            if (Items.Any(s => s.JoinCode == section.JoinCode))
                throw new UniqueConstraintViolationException("A section with this join code already exists.");
            Items.Add(section);
        }
        return Task.CompletedTask;
    }
}

public sealed class InMemoryRefreshTokenStore : IRefreshTokenStore
{
    private readonly object _gate = new();
    public Dictionary<string, RefreshTokenRecord> Items { get; } = new();

    public Task AddAsync(RefreshTokenRecord token, CancellationToken ct)
    {
        lock (_gate) Items.Add(token.TokenHash, token);
        return Task.CompletedTask;
    }

    public Task<RefreshTokenRecord?> TryConsumeAsync(string tokenHash, string replacedByHash, DateTime nowUtc, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!Items.TryGetValue(tokenHash, out var t) || t.RevokedAtUtc is not null
                || t.ReplacedByHash is not null || t.ExpiresAtUtc <= nowUtc)
                return Task.FromResult<RefreshTokenRecord?>(null);

            Items[tokenHash] = t with { ReplacedByHash = replacedByHash };
            return Task.FromResult<RefreshTokenRecord?>(t);
        }
    }

    public Task<RefreshTokenRecord?> GetByHashAsync(string tokenHash, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(Items.GetValueOrDefault(tokenHash));
    }

    public Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken ct)
    {
        lock (_gate)
        {
            foreach (var key in Items.Where(kv => kv.Value.FamilyId == familyId && kv.Value.RevokedAtUtc is null)
                                     .Select(kv => kv.Key).ToList())
                Items[key] = Items[key] with { RevokedAtUtc = nowUtc };
        }
        return Task.CompletedTask;
    }
}

// A clock tests can move forward.
// Stores snapshots, not live objects, so each load is a separate copy and the version check
// behaves like MongoDB's: saving a stale copy throws ConcurrencyConflictException.
public sealed class InMemoryFarmRepository : IFarmRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Farm> _byOwner = new();

    public int Count { get { lock (_gate) return _byOwner.Count; } }

    public Task<Farm?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byOwner.TryGetValue(ownerId.Value, out var f) ? Copy(f, f.Version) : null);
    }

    public Task AddAsync(Farm farm, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_byOwner.ContainsKey(farm.OwnerId.Value))
                throw new UniqueConstraintViolationException("A farm for this learner already exists.");
            _byOwner[farm.OwnerId.Value] = Copy(farm, 1);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Farm farm, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byOwner.TryGetValue(farm.OwnerId.Value, out var stored) || stored.Version != farm.Version)
                throw new ConcurrencyConflictException("The farm was changed by another request. Reload and try again.");
            _byOwner[farm.OwnerId.Value] = Copy(farm, farm.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static Farm Copy(Farm f, long version) => Farm.FromPersistence(
        f.Id, f.OwnerId, f.Rows, f.Columns, f.CreatedAtUtc,
        f.Plots.Select(p => LandPlot.FromPersistence(p.Id, p.Row, p.Column, p.Status, p.UnlockCost, p.UnlockedAtUtc, p.OccupantId)),
        version);
}

// Snapshots like the farm store; also enforces "one growing crop per plot" like the Mongo index.
public sealed class InMemoryCropRepository : ICropRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Crop> _byId = new();

    public int Count { get { lock (_gate) return _byId.Count; } }

    public Task<Crop?> GetByIdAsync(CropId id, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byId.TryGetValue(id.Value, out var c) ? Copy(c, c.Version) : null);
    }

    public Task<IReadOnlyList<Crop>> ListActiveByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Crop>>(_byId.Values
                .Where(c => c.OwnerId == ownerId && !c.IsHarvested)
                .OrderBy(c => c.PlantedAtUtc).Select(c => Copy(c, c.Version)).ToList());
    }

    public Task<IReadOnlyList<Crop>> ListHarvestedByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Crop>>(_byId.Values.Where(c => c.OwnerId == ownerId && c.IsHarvested)
                .OrderBy(c => c.HarvestedAtUtc).Select(c => Copy(c, c.Version)).ToList());
    }

    public Task AddAsync(Crop crop, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_byId.Values.Any(c => c.PlotId == crop.PlotId && !c.IsHarvested))
                throw new UniqueConstraintViolationException("A growing crop on this plot already exists.");
            _byId[crop.Id.Value] = Copy(crop, 1);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Crop crop, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(crop.Id.Value, out var stored) || stored.Version != crop.Version)
                throw new ConcurrencyConflictException("The crop was changed by another request. Reload and try again.");
            _byId[crop.Id.Value] = Copy(crop, crop.Version + 1);
        }
        return Task.CompletedTask;
    }

    public Task DeleteAsync(CropId id, CancellationToken ct)
    {
        lock (_gate) _byId.Remove(id.Value);
        return Task.CompletedTask;
    }

    private static Crop Copy(Crop c, long version) => Crop.FromPersistence(
        c.Id, c.OwnerId, c.FarmId, c.PlotId, c.CropCode, c.PlantedAtUtc, c.LastWateredAtUtc,
        c.LastFertilizedAtUtc, c.HarvestedAtUtc, c.HarvestedQuantity, c.CareLog.ToList(), version);
}

public sealed class InMemoryAttemptRepository : IAttemptSessionRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, AttemptSession> _byId = new();

    public int Count { get { lock (_gate) return _byId.Count; } }

    public Task<AttemptSession?> GetByIdAsync(AttemptId id, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byId.TryGetValue(id.Value, out var a) ? Copy(a, a.Version) : null);
    }

    public Task<AttemptSession?> FindOpenAsync(LearnerId learnerId, string activityCode, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult(_byId.Values
                .Where(a => a.LearnerId == learnerId && a.ActivityCode == activityCode && !a.IsCompleted)
                .Select(a => Copy(a, a.Version)).FirstOrDefault());
    }

    public Task<IReadOnlyList<AttemptSession>> ListCompletedAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<AttemptSession>>(_byId.Values
                .Where(a => a.LearnerId == learnerId && a.IsCompleted).OrderBy(a => a.CompletedAtUtc)
                .Select(a => Copy(a, a.Version)).ToList());
    }

    public Task AddAsync(AttemptSession attempt, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_byId.Values.Any(a => a.LearnerId == attempt.LearnerId && a.ActivityCode == attempt.ActivityCode && !a.IsCompleted))
                throw new UniqueConstraintViolationException("An open attempt at this activity already exists.");
            _byId[attempt.Id.Value] = Copy(attempt, 1);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(AttemptSession attempt, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(attempt.Id.Value, out var stored) || stored.Version != attempt.Version)
                throw new ConcurrencyConflictException("The attempt was changed by another request. Reload and try again.");
            _byId[attempt.Id.Value] = Copy(attempt, attempt.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static AttemptSession Copy(AttemptSession a, long version) => AttemptSession.FromPersistence(
        a.Id, a.LearnerId, a.ActivityCode, a.ActivityVersion, a.StartedAtUtc, a.CompletedAtUtc, a.MaxScore,
        a.Responses.ToList(), version, a.Mode);
}

// Pays each source key once and adds to the learner's balance, like the Mongo ledger.
public sealed class InMemoryPointsLedger : IPointsLedger
{
    private readonly object _gate = new();
    private readonly InMemoryLearnerRepository _learners;
    public List<PointAward> Entries { get; } = new();

    public InMemoryPointsLedger(InMemoryLearnerRepository learners) => _learners = learners;

    public int TotalFor(LearnerId learnerId) { lock (_gate) return Entries.Where(e => e.LearnerId == learnerId).Sum(e => e.Amount); }

    public Task<bool> AwardAsync(PointAward award, CancellationToken ct)
    {
        lock (_gate)
        {
            if (Entries.FirstOrDefault(e => e.SourceKey == award.SourceKey) is { } paid)
                return Task.FromResult(paid.Origin == award.Origin);
            Entries.Add(award);
            _learners.Items.FirstOrDefault(l => l.Id == award.LearnerId)?.AwardPoints(award.Amount);
        }
        return Task.FromResult(true);
    }

    public Task<int> SettleAsync(LearnerId learnerId, CancellationToken ct) => Task.FromResult(TotalFor(learnerId));

    public Task<PointsHistoryPage> HistoryAsync(LearnerId learnerId, int page, int pageSize, CancellationToken ct)
    {
        lock (_gate)
        {
            var mine = Entries.Where(e => e.LearnerId == learnerId).Reverse().ToList();
            var slice = mine.Skip((page - 1) * pageSize).Take(pageSize)
                .Select(e => new PointsEntry(e.Amount, e.Reason, e.SourceKey, e.AtUtc)).ToList();
            return Task.FromResult(new PointsHistoryPage(slice, page, pageSize, mine.Count));
        }
    }

    // Test helper: credit points as if an activity had paid them.
    public Task GiveAsync(LearnerId learnerId, int amount, string? key = null) =>
        AwardAsync(new PointAward(learnerId, amount, key ?? $"test:{Guid.NewGuid()}", "Test award", DateTime.UtcNow), default);
}

public sealed class InMemoryLearnerRewardRepository : ILearnerRewardRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<(Guid, string), LearnerReward> _claims = new();

    public Task<IReadOnlyList<LearnerReward>> ListAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<LearnerReward>>(
                _claims.Where(c => c.Key.Item1 == learnerId.Value).Select(c => Copy(c.Value)).ToList());
    }

    public Task<LearnerReward?> GetAsync(LearnerId learnerId, string rewardCode, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_claims.TryGetValue((learnerId.Value, rewardCode), out var c) ? Copy(c) : null);
    }

    public Task AddAsync(LearnerReward reward, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_claims.TryAdd((reward.LearnerId.Value, reward.RewardCode), Copy(reward)))
                throw new UniqueConstraintViolationException("This reward claim already exists.");
        }
        return Task.CompletedTask;
    }

    public Task MarkItemsDeliveredAsync(LearnerId learnerId, string rewardCode, CancellationToken ct)
    {
        lock (_gate)
            if (_claims.TryGetValue((learnerId.Value, rewardCode), out var c)) c.MarkItemsDelivered();
        return Task.CompletedTask;
    }

    private static LearnerReward Copy(LearnerReward r) =>
        LearnerReward.FromPersistence(r.LearnerId, r.RewardCode, r.ClaimedAtUtc, r.ItemsDelivered);
}

// Levels at 0 / 10 / 30 points. "sign" is free; "seed-pack" (3 pechay seeds) needs level 2;
// "gold" needs level 2 and 20 points.
public sealed class TestProgressionCatalog : IProgressionCatalog
{
    public LevelTable Levels { get; } = new(new LevelDefinition[]
    {
        new(1, "One", 0), new(2, "Two", 10), new(3, "Three", 30)
    });

    public IReadOnlyList<RewardDefinition> Rewards { get; } = new RewardDefinition[]
    {
        new("sign", "Sign", "A sign.", RewardKind.Decoration, 1),
        new("seed-pack", "Seed pack", "Seeds.", RewardKind.ResourcePack, 2, items: new[] { new RewardItem("seed-pechay", 3) }),
        new("gold", "Gold", "Shiny.", RewardKind.Decoration, 2, requiredPoints: 20),
    };

    public RewardDefinition? FindReward(string code) => Rewards.FirstOrDefault(r => r.Code == code);
}

// Snapshot copies + version check, like the Mongo inventory store.
public sealed class InMemoryInventoryRepository : IInventoryRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, LearnerInventory> _byLearner = new();

    public Task<LearnerInventory?> GetAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byLearner.TryGetValue(learnerId.Value, out var i) ? Copy(i, i.Version) : null);
    }

    public Task AddAsync(LearnerInventory inventory, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_byLearner.ContainsKey(inventory.Id.Value))
                throw new UniqueConstraintViolationException("An inventory for this learner already exists.");
            _byLearner[inventory.Id.Value] = Copy(inventory, 1);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(LearnerInventory inventory, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byLearner.TryGetValue(inventory.Id.Value, out var stored) || stored.Version != inventory.Version)
                throw new ConcurrencyConflictException("The inventory was changed by another request. Reload and try again.");
            _byLearner[inventory.Id.Value] = Copy(inventory, inventory.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static LearnerInventory Copy(LearnerInventory i, long version) => LearnerInventory.FromPersistence(
        i.Id, i.Holdings.ToDictionary(h => h.Key, h => h.Value), i.RecentOperations.ToList(),
        i.CreatedAtUtc, i.UpdatedAtUtc, version);
}

// Small item catalog: 5 pechay seeds and 2 fertilizer to start; "tiny" holds only 3.
public sealed class TestItemCatalog : IItemCatalog
{
    public static readonly ItemDefinition PechaySeed = new("seed-pechay", "Pechay seeds", ItemCategory.Seed, 50, 5);
    public static readonly ItemDefinition Pechay = new("produce-pechay", "Pechay", ItemCategory.Produce, 200);
    public static readonly ItemDefinition Fertilizer = new("fertilizer", "Organic fertilizer", ItemCategory.Fertilizer, 50, 2);
    public static readonly ItemDefinition Tiny = new("tiny", "Tiny", ItemCategory.Egg, 3);

    public static readonly ItemDefinition StarterFeed = new("feed-starter", "Chick starter feed", ItemCategory.Feed, 100);
    public static readonly ItemDefinition LayerFeed = new("feed-layer", "Layer feed", ItemCategory.Feed, 100);
    public static readonly ItemDefinition Egg = new("egg", "Eggs", ItemCategory.Egg, 300);

    public IReadOnlyList<ItemDefinition> All { get; } = new[] { PechaySeed, Pechay, Fertilizer, Tiny, StarterFeed, LayerFeed, Egg };
    public ItemDefinition? Find(string code) => All.FirstOrDefault(i => i.Code == code);
}

// Snapshot copies + version checks, like the Mongo poultry stores.
public sealed class InMemoryCoopRepository : ICoopRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Coop> _byOwner = new();
    public int Count { get { lock (_gate) return _byOwner.Count; } }

    public Task<Coop?> GetByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byOwner.TryGetValue(ownerId.Value, out var c) ? Copy(c, c.Version) : null);
    }

    public Task AddAsync(Coop coop, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_byOwner.ContainsKey(coop.OwnerId.Value)) throw new UniqueConstraintViolationException("A coop for this learner already exists.");
            _byOwner[coop.OwnerId.Value] = Copy(coop, 1);
        }
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Coop coop, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byOwner.TryGetValue(coop.OwnerId.Value, out var stored) || stored.Version != coop.Version)
                throw new ConcurrencyConflictException("The coop was changed by another request.");
            _byOwner[coop.OwnerId.Value] = Copy(coop, coop.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static Coop Copy(Coop c, long version) => Coop.FromPersistence(c.Id, c.OwnerId, c.Capacity, c.BuiltAtUtc,
        c.LastCleanedAtUtc, c.ChickenIds.ToList(), c.CareLog.ToList(), version);
}

public sealed class InMemoryChickenRepository : IChickenRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Chicken> _byId = new();
    public int Count { get { lock (_gate) return _byId.Count; } }

    public Task<Chicken?> GetByIdAsync(Domain.Poultry.ValueObjects.ChickenId id, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byId.TryGetValue(id.Value, out var c) ? Copy(c, c.Version) : null);
    }

    public Task<IReadOnlyList<Chicken>> ListByOwnerAsync(LearnerId ownerId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Chicken>>(_byId.Values.Where(c => c.OwnerId == ownerId)
                .OrderBy(c => c.AcquiredAtUtc).Select(c => Copy(c, c.Version)).ToList());
    }

    public Task AddAsync(Chicken chicken, CancellationToken ct)
    {
        lock (_gate) _byId[chicken.Id.Value] = Copy(chicken, 1);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Chicken chicken, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(chicken.Id.Value, out var stored) || stored.Version != chicken.Version)
                throw new ConcurrencyConflictException("The bird was changed by another request.");
            _byId[chicken.Id.Value] = Copy(chicken, chicken.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static Chicken Copy(Chicken c, long version) => Chicken.FromPersistence(c.Id, c.OwnerId, c.CoopId, c.BreedCode,
        c.Name, c.AcquiredAtUtc, c.LastFedAtUtc, c.LastWateredAtUtc, c.LayBanked, c.LayAnchorUtc, c.Collections,
        c.EggsCollected, c.CareLog.ToList(), version, c.CollectionLog.ToList());
}

// Round numbers: "hen" lays from 10h, an egg every 4h, feed lasts 12h, water 8h, nest of 3.
// "fancy" is the same but needs level 2.
public sealed class TestBreedCatalog : IBreedCatalog
{
    public static readonly Domain.Poultry.ValueObjects.BreedDefinition Hen = new("hen", "Hen",
        TimeSpan.FromHours(10), TimeSpan.FromHours(4), TimeSpan.FromHours(12), TimeSpan.FromHours(8), 3);
    public static readonly Domain.Poultry.ValueObjects.BreedDefinition Fancy = new("fancy", "Fancy",
        TimeSpan.FromHours(10), TimeSpan.FromHours(4), TimeSpan.FromHours(12), TimeSpan.FromHours(8), 3, requiredLevel: 2);

    public IReadOnlyList<Domain.Poultry.ValueObjects.BreedDefinition> All { get; } = new[] { Hen, Fancy };
    public Domain.Poultry.ValueObjects.BreedDefinition? Find(string code) => All.FirstOrDefault(b => b.Code == code);
}

// Weather the test controls.
public sealed class FixedWeather : IWeatherService
{
    public WeatherReading Reading { get; set; } = WeatherReading.Clear();
    public WeatherReading ReadingAt(DateTime nowUtc) => Reading;
}

// A small catalog with round numbers: seedling 6h, vegetative 24h, mature 72h, water every 12h.
public sealed class TestCropCatalog : ICropCatalog
{
    public static readonly CropDefinition Pechay = new("pechay", "Pechay",
        TimeSpan.FromHours(6), TimeSpan.FromHours(24), TimeSpan.FromHours(72),
        TimeSpan.FromHours(12), TimeSpan.FromHours(24), 6, "heads");

    // Same as pechay but needs level 2 (TestProgressionCatalog: 10 points), and uses pechay seeds.
    public static readonly CropDefinition Upo = new("upo", "Upo",
        TimeSpan.FromHours(6), TimeSpan.FromHours(24), TimeSpan.FromHours(72),
        TimeSpan.FromHours(12), TimeSpan.FromHours(24), 6, "gourds", seedItemCode: "seed-pechay",
        produceItemCode: "produce-pechay", requiredLevel: 2);

    public IReadOnlyList<CropDefinition> All { get; } = new[] { Pechay, Upo };
    public CropDefinition? Find(string code) => All.FirstOrDefault(d => d.Code == code);
}

public sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

// Missions: snapshot copies + version check, like the Mongo store.
public sealed class InMemoryMissionRepository : IMissionRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Domain.Missions.Entities.Mission> _byId = new();

    public int Count { get { lock (_gate) return _byId.Count; } }

    public Task<Domain.Missions.Entities.Mission?> GetByIdAsync(Domain.Missions.ValueObjects.MissionId id, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byId.TryGetValue(id.Value, out var m) ? Copy(m, m.Version) : null);
    }

    public Task<IReadOnlyList<Domain.Missions.Entities.Mission>> ListBySectionAsync(SectionId sectionId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Domain.Missions.Entities.Mission>>(_byId.Values
                .Where(m => m.SectionId == sectionId).OrderByDescending(m => m.AssignedAtUtc).Select(m => Copy(m, m.Version)).ToList());
    }

    public Task AddAsync(Domain.Missions.Entities.Mission mission, CancellationToken ct)
    {
        lock (_gate) _byId[mission.Id.Value] = Copy(mission, 1);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Domain.Missions.Entities.Mission mission, CancellationToken ct)
    {
        lock (_gate)
        {
            if (!_byId.TryGetValue(mission.Id.Value, out var stored) || stored.Version != mission.Version)
                throw new ConcurrencyConflictException("The mission was changed by another request.");
            _byId[mission.Id.Value] = Copy(mission, mission.Version + 1);
        }
        return Task.CompletedTask;
    }

    private static Domain.Missions.Entities.Mission Copy(Domain.Missions.Entities.Mission m, long version) =>
        Domain.Missions.Entities.Mission.FromPersistence(m.Id, m.SectionId, m.TeacherId, m.Title, m.Description, m.Goals.ToList(),
            m.RewardPoints, m.AssignedAtUtc, m.DueAtUtc, m.ClosedAtUtc, version);
}

public sealed class InMemoryMissionCompletionRepository : IMissionCompletionRepository
{
    private readonly object _gate = new();
    private readonly List<Domain.Missions.Entities.MissionCompletion> _items = new();

    public int Count { get { lock (_gate) return _items.Count; } }

    public Task<Domain.Missions.Entities.MissionCompletion?> GetAsync(Domain.Missions.ValueObjects.MissionId missionId,
        LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_items.FirstOrDefault(c => c.MissionId == missionId && c.LearnerId == learnerId));
    }

    public Task<IReadOnlyList<Domain.Missions.Entities.MissionCompletion>> ListByLearnerAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Domain.Missions.Entities.MissionCompletion>>(_items.Where(c => c.LearnerId == learnerId).ToList());
    }

    public Task<IReadOnlyList<Domain.Missions.Entities.MissionCompletion>> ListByMissionAsync(Domain.Missions.ValueObjects.MissionId missionId,
        CancellationToken ct)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Domain.Missions.Entities.MissionCompletion>>(_items.Where(c => c.MissionId == missionId).ToList());
    }

    public Task AddAsync(Domain.Missions.Entities.MissionCompletion completion, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_items.Any(c => c.MissionId == completion.MissionId && c.LearnerId == completion.LearnerId))
                throw new UniqueConstraintViolationException("This mission completion already exists.");
            _items.Add(completion);
        }
        return Task.CompletedTask;
    }
}

public sealed class InMemoryLearnerBadgeRepository : ILearnerBadgeRepository
{
    private readonly object _gate = new();
    private readonly List<LearnerBadge> _items = new();

    public int Count { get { lock (_gate) return _items.Count; } }

    public Task<IReadOnlyList<LearnerBadge>> ListAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<LearnerBadge>>(_items.Where(b => b.LearnerId == learnerId).ToList());
    }

    public Task<LearnerBadge?> GetAsync(LearnerId learnerId, string badgeCode, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_items.FirstOrDefault(b => b.LearnerId == learnerId && b.BadgeCode == badgeCode));
    }

    public Task AddAsync(LearnerBadge badge, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_items.Any(b => b.LearnerId == badge.LearnerId && b.BadgeCode == badge.BadgeCode))
                throw new UniqueConstraintViolationException("This badge already exists.");
            _items.Add(badge);
        }
        return Task.CompletedTask;
    }
}

// learner_progress: keeps the newest generation, like the Mongo store.
public sealed class InMemoryLearnerProgressRepository : ILearnerProgressRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Application.Features.Reporting.Common.LearnerProgress> _byLearner = new();

    public int Saves { get; private set; }

    public Task<Application.Features.Reporting.Common.LearnerProgress?> GetAsync(LearnerId learnerId, CancellationToken ct)
    {
        lock (_gate) return Task.FromResult(_byLearner.GetValueOrDefault(learnerId.Value));
    }

    public Task<IReadOnlyList<Application.Features.Reporting.Common.LearnerProgress>> ListBySectionAsync(SectionId sectionId, CancellationToken ct)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<Application.Features.Reporting.Common.LearnerProgress>>(
                _byLearner.Values.Where(p => p.SectionId == sectionId).ToList());
    }

    public Task SaveAsync(Application.Features.Reporting.Common.LearnerProgress progress, CancellationToken ct)
    {
        lock (_gate)
        {
            Saves++;
            if (!_byLearner.TryGetValue(progress.LearnerId.Value, out var stored) || stored.Generation <= progress.Generation)
                _byLearner[progress.LearnerId.Value] = progress;
        }
        return Task.CompletedTask;
    }
}
