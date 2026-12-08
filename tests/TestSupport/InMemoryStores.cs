using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Catalog;
using Application.Abstractions.Services;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using Domain.Farms.Entities;
using Domain.Gamification.ValueObjects;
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
        a.Responses.ToList(), version);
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

    public IReadOnlyList<CropDefinition> All { get; } = new[] { Pechay };
    public CropDefinition? Find(string code) => All.FirstOrDefault(d => d.Code == code);
}

public sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}
