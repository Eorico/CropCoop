using Domain.Common;
using Domain.Gamification.ValueObjects;

namespace Domain.Gamification.Rules;

// Levels are derived from total points, never stored: the ledger stays the single source of truth.
public sealed class LevelTable
{
    public IReadOnlyList<LevelDefinition> Levels { get; }

    public LevelTable(IEnumerable<LevelDefinition> levels)
    {
        var ordered = levels.OrderBy(l => l.Number).ToList();
        if (ordered.Count == 0) throw new DomainException("There must be at least one level.");
        if (ordered[0].Number != 1 || ordered[0].MinPoints != 0)
            throw new DomainException("Level 1 must start at 0 points.");
        for (var i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].Number != ordered[i - 1].Number + 1)
                throw new DomainException("Level numbers must be consecutive.");
            if (ordered[i].MinPoints <= ordered[i - 1].MinPoints)
                throw new DomainException("Each level must need more points than the one before.");
        }
        Levels = ordered;
    }

    public LevelStanding StandingFor(int points)
    {
        if (points < 0) throw new DomainException("Points cannot be negative.");
        var index = Levels.Count - 1;
        while (Levels[index].MinPoints > points) index--;
        return new LevelStanding(points, Levels[index], index + 1 < Levels.Count ? Levels[index + 1] : null);
    }

    public int MaxLevel => Levels[^1].Number;
}
