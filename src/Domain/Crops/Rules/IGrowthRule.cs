using Domain.Crops.ValueObjects;

namespace Domain.Crops.Rules;

// How a crop type moves through its growth stages (strategy, chosen by the catalog entry).
public interface IGrowthRule
{
    GrowthStage Stage(TimeSpan elapsed, CropDefinition definition);
}

// The default: fixed time thresholds from the catalog entry.
public sealed class StagedGrowthRule : IGrowthRule
{
    public static readonly StagedGrowthRule Instance = new();

    public GrowthStage Stage(TimeSpan elapsed, CropDefinition d) =>
        elapsed >= d.MatureAfter ? GrowthStage.Mature
        : elapsed >= d.VegetativeAfter ? GrowthStage.Vegetative
        : elapsed >= d.SeedlingAfter ? GrowthStage.Seedling
        : GrowthStage.Seed;
}
