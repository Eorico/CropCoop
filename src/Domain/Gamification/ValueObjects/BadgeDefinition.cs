using Domain.Common;
using Domain.Identity.ValueObjects;
using Domain.Progression.ValueObjects;

namespace Domain.Gamification.ValueObjects;

// A one-time achievement. Earned when every goal is met (counting everything the learner has done);
// claimed once, for Points.
public sealed record BadgeDefinition
{
    public string Code { get; }
    public string Name { get; }
    public string Description { get; }
    public IReadOnlyList<Goal> Goals { get; }
    public int Points { get; }

    public BadgeDefinition(string code, string name, string description, IReadOnlyList<Goal> goals, int points)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("A badge needs a code.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A badge needs a name.");
        if (goals.Count == 0) throw new DomainException($"Badge '{code}' needs at least one goal.");
        if (points < 0) throw new DomainException("Badge points cannot be negative.");
        Code = code;
        Name = name;
        Description = description;
        Goals = goals;
        Points = points;
    }
}

public sealed record LearnerBadge(LearnerId LearnerId, string BadgeCode, DateTime EarnedAtUtc);
