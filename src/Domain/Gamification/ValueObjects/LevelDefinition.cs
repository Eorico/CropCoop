using Domain.Common;

namespace Domain.Gamification.ValueObjects;

// One step of progression: reached once a learner's total points are at least MinPoints.
public sealed record LevelDefinition
{
    public int Number { get; }
    public string Title { get; }
    public int MinPoints { get; }

    public LevelDefinition(int number, string title, int minPoints)
    {
        if (number < 1) throw new DomainException("Levels start at 1.");
        if (string.IsNullOrWhiteSpace(title)) throw new DomainException("A level needs a title.");
        if (minPoints < 0) throw new DomainException("A level threshold cannot be negative.");
        Number = number;
        Title = title;
        MinPoints = minPoints;
    }
}

// Where a learner stands: their level, and how far they are to the next one (null at the top).
public sealed record LevelStanding(int Points, LevelDefinition Level, LevelDefinition? Next)
{
    public int PointsToNext => Next is null ? 0 : Next.MinPoints - Points;

    // 0-100 through the current level; 100 at the top level.
    public int ProgressPercent => Next is null
        ? 100
        : (int)Math.Floor(100.0 * (Points - Level.MinPoints) / (Next.MinPoints - Level.MinPoints));
}
