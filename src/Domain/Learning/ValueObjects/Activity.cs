using Domain.Common;

namespace Domain.Learning.ValueObjects;

// A competency task (e.g. "Watering Management") made of decision points. Catalog content, versioned.
public sealed record Activity
{
    public string Code { get; }
    public int Version { get; }
    public string Title { get; }
    public string Competency { get; }
    public string Description { get; }
    public IReadOnlyList<DecisionPoint> DecisionPoints { get; }
    public int CompletionBonus { get; }

    // The learner level needed to start it (levels come from points).
    public int RequiredLevel { get; }

    // Medal times for the timed challenge mode.
    public ChallengeTargets ChallengeTargets { get; }

    public Activity(string code, int version, string title, string competency, string description,
        IReadOnlyList<DecisionPoint> decisionPoints, int completionBonus, int requiredLevel = 1,
        ChallengeTargets? challengeTargets = null)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("An activity needs a code.");
        if (decisionPoints.Count == 0) throw new DomainException($"Activity '{code}' has no decision points.");
        if (decisionPoints.Select(d => d.Id).Distinct().Count() != decisionPoints.Count)
            throw new DomainException($"Activity '{code}' has duplicate decision point ids.");
        if (completionBonus < 0) throw new DomainException("A completion bonus cannot be negative.");
        if (requiredLevel < 1) throw new DomainException("An activity's level must be at least 1.");

        Code = code;
        Version = version;
        Title = title;
        Competency = competency;
        Description = description;
        DecisionPoints = decisionPoints;
        CompletionBonus = completionBonus;
        RequiredLevel = requiredLevel;
        ChallengeTargets = challengeTargets ?? ChallengeTargets.PerDecision(decisionPoints.Count);
    }

    public int MaxPoints => DecisionPoints.Sum(d => d.Points);

    public DecisionPoint? FindDecision(string decisionPointId) => DecisionPoints.FirstOrDefault(d => d.Id == decisionPointId);
}
