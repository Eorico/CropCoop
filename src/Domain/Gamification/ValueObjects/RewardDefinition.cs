using Domain.Common;

namespace Domain.Gamification.ValueObjects;

public enum RewardKind
{
    Decoration = 0,     // cosmetic farm item, placed by the client
    ResourcePack = 1    // grants simulation items into the inventory when claimed
}

public sealed record RewardItem(string ItemCode, int Quantity);

// A reward a learner unlocks by progress. Points are not spent: reaching the level (and, if set,
// the points total) makes it claimable, and each learner can claim each reward once.
public sealed record RewardDefinition
{
    public string Code { get; }
    public string Name { get; }
    public string Description { get; }
    public RewardKind Kind { get; }
    public int RequiredLevel { get; }
    public int RequiredPoints { get; }
    public IReadOnlyList<RewardItem> Items { get; }

    public RewardDefinition(string code, string name, string description, RewardKind kind,
        int requiredLevel, int requiredPoints = 0, IReadOnlyList<RewardItem>? items = null)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("A reward needs a code.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A reward needs a name.");
        if (requiredLevel < 1) throw new DomainException("A reward's level must be at least 1.");
        if (requiredPoints < 0) throw new DomainException("A reward's points cannot be negative.");
        items ??= Array.Empty<RewardItem>();
        if (kind == RewardKind.ResourcePack && items.Count == 0)
            throw new DomainException($"Resource pack '{code}' must grant at least one item.");
        if (kind == RewardKind.Decoration && items.Count > 0)
            throw new DomainException($"Decoration '{code}' cannot grant items.");
        if (items.Any(i => i.Quantity <= 0)) throw new DomainException("Reward item quantities must be positive.");

        Code = code;
        Name = name;
        Description = description;
        Kind = kind;
        RequiredLevel = requiredLevel;
        RequiredPoints = requiredPoints;
        Items = items;
    }

    public bool IsUnlockedFor(LevelStanding standing) =>
        standing.Level.Number >= RequiredLevel && standing.Points >= RequiredPoints;
}
