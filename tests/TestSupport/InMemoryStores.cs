using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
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
public sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}
