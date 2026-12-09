using Domain.Common;
using Domain.Crops.Rules;

namespace Domain.Crops.ValueObjects;

// Catalog entry for a crop type: how fast it grows, how often it needs water, what it yields.
// New crops are new definitions (plus, if needed, a new growth rule); crop code does not change.
public sealed record CropDefinition
{
    public string Code { get; }
    public string Name { get; }
    public TimeSpan SeedlingAfter { get; }
    public TimeSpan VegetativeAfter { get; }
    public TimeSpan MatureAfter { get; }
    public TimeSpan WaterInterval { get; }
    public TimeSpan FertilizeInterval { get; }
    public int BaseYield { get; }
    public string YieldUnit { get; }
    public IGrowthRule GrowthRule { get; }

    // Inventory links: planting uses one seed; harvest gives the produce plus some seeds back.
    public string SeedItemCode { get; }
    public string ProduceItemCode { get; }
    public int SeedsReturnedOnHarvest { get; }

    // The learner level needed to plant it.
    public int RequiredLevel { get; }

    public CropDefinition(string code, string name, TimeSpan seedlingAfter, TimeSpan vegetativeAfter,
        TimeSpan matureAfter, TimeSpan waterInterval, TimeSpan fertilizeInterval, int baseYield,
        string yieldUnit, IGrowthRule? growthRule = null, string? seedItemCode = null,
        string? produceItemCode = null, int seedsReturnedOnHarvest = 2, int requiredLevel = 1)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new DomainException("A crop needs a code.");
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A crop needs a name.");
        if (seedlingAfter <= TimeSpan.Zero || vegetativeAfter <= seedlingAfter || matureAfter <= vegetativeAfter)
            throw new DomainException("Growth stages must come one after another.");
        if (waterInterval <= TimeSpan.Zero || fertilizeInterval <= TimeSpan.Zero)
            throw new DomainException("Care intervals must be positive.");
        if (baseYield <= 0) throw new DomainException("A crop must yield something.");

        Code = code;
        Name = name;
        SeedlingAfter = seedlingAfter;
        VegetativeAfter = vegetativeAfter;
        MatureAfter = matureAfter;
        WaterInterval = waterInterval;
        FertilizeInterval = fertilizeInterval;
        BaseYield = baseYield;
        YieldUnit = yieldUnit;
        if (seedsReturnedOnHarvest < 0) throw new DomainException("Seeds returned cannot be negative.");
        if (requiredLevel < 1) throw new DomainException("A crop's level must be at least 1.");
        RequiredLevel = requiredLevel;
        GrowthRule = growthRule ?? StagedGrowthRule.Instance;
        SeedItemCode = seedItemCode ?? $"seed-{code}";
        ProduceItemCode = produceItemCode ?? $"produce-{code}";
        SeedsReturnedOnHarvest = seedsReturnedOnHarvest;
    }
}

public sealed record HarvestYield(int Quantity, string Unit);
