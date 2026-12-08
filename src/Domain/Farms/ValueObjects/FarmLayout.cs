namespace Domain.Farms.ValueObjects;

// The grid a new farm starts with, and how many points each plot needs before it can be
// unlocked. A cost of 0 means the plot starts unlocked.
public sealed record FarmLayout(int Rows, int Columns, IReadOnlyList<int> UnlockCosts)
{
    // 3 x 3 grid: the first row starts open; the rest open as the learner earns points.
    public static readonly FarmLayout Starter = new(3, 3, new[]
    {
        0,   0,   0,
        25,  50,  75,
        100, 150, 200
    });

    public int PlotCount => Rows * Columns;
}
