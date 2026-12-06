using Domain.Common;
using Domain.Identity.Events;
using Domain.Identity.ValueObjects;

namespace Domain.Identity.Entities;

public sealed class Learner : AggregateRoot<LearnerId>
{
    public const int MaxNameLength = 100;

    public string Name { get; private set; } = default!;
    public SectionId SectionId { get; private set; }
    public Email Email { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public Role Role { get; private set; }
    public int Points { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private Learner() { }

    // A learner always belongs to exactly one existing section (the one whose join code they used).
    public static Learner Register(string name, SectionId sectionId, Email email, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Name is required.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException("Name is too long.");
        if (sectionId.Value == Guid.Empty) throw new DomainException("Section is required.");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new DomainException("Password hash is required.");

        var learner = new Learner
        {
            Id = LearnerId.New(),
            Name = name.Trim(),
            SectionId = sectionId,
            Email = email,
            PasswordHash = passwordHash,
            Role = Role.Learner,
            Points = 0,
            CreatedAtUtc = DateTime.UtcNow
        };
        learner.Raise(new LearnerRegistered(learner.Id, learner.SectionId));
        return learner;
    }

    // Rebuilds a stored learner exactly as saved, raising no events. Persistence adapter only.
    public static Learner FromPersistence(LearnerId id, string name, SectionId sectionId, Email email,
        string passwordHash, Role role, int points, DateTime createdAtUtc) => new()
    {
        Id = id,
        Name = name,
        SectionId = sectionId,
        Email = email,
        PasswordHash = passwordHash,
        Role = role,
        Points = points,
        CreatedAtUtc = createdAtUtc
    };

    // Points are awarded only through the aggregate (server authority, non-negative invariant).
    public void AwardPoints(int amount)
    {
        if (amount < 0) throw new DomainException("Points awarded cannot be negative.");
        Points += amount;
    }
}
