using Domain.Common;
using Domain.Crops.Events;
using Domain.Crops.ValueObjects;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Crops.Entities;

// One planting on one plot, from seed to harvest. Growth and soil moisture are worked out from
// trusted UTC timestamps (never stored, never sent by the client); care actions are judged here.
public sealed class Crop : AggregateRoot<CropId>
{
    private readonly List<CareRecord> _careLog = new();

    public LearnerId OwnerId { get; private set; }
    public FarmId FarmId { get; private set; }
    public PlotId PlotId { get; private set; }
    public string CropCode { get; private set; } = default!;
    public DateTime PlantedAtUtc { get; private set; }
    public DateTime LastWateredAtUtc { get; private set; }
    public DateTime? LastFertilizedAtUtc { get; private set; }
    public DateTime? HarvestedAtUtc { get; private set; }
    public int? HarvestedQuantity { get; private set; }
    public IReadOnlyList<CareRecord> CareLog => _careLog.AsReadOnly();

    public bool IsHarvested => HarvestedAtUtc is not null;
    public int Mistakes => _careLog.Count(c => !c.WasCorrect);

    private Crop() { }

    // Planting includes the first watering.
    public static Crop Plant(LearnerId ownerId, FarmId farmId, PlotId plotId, CropDefinition definition, DateTime nowUtc)
    {
        if (ownerId.Value == Guid.Empty) throw new DomainException("A crop needs an owner.");

        var crop = new Crop
        {
            Id = CropId.New(),
            OwnerId = ownerId,
            FarmId = farmId,
            PlotId = plotId,
            CropCode = definition.Code,
            PlantedAtUtc = nowUtc,
            LastWateredAtUtc = nowUtc
        };
        crop.Raise(new CropPlanted(crop.Id, ownerId, plotId, definition.Code));
        return crop;
    }

    public static Crop FromPersistence(CropId id, LearnerId ownerId, FarmId farmId, PlotId plotId, string cropCode,
        DateTime plantedAtUtc, DateTime lastWateredAtUtc, DateTime? lastFertilizedAtUtc, DateTime? harvestedAtUtc,
        int? harvestedQuantity, IEnumerable<CareRecord> careLog, long version)
    {
        var crop = new Crop
        {
            Id = id,
            OwnerId = ownerId,
            FarmId = farmId,
            PlotId = plotId,
            CropCode = cropCode,
            PlantedAtUtc = plantedAtUtc,
            LastWateredAtUtc = lastWateredAtUtc,
            LastFertilizedAtUtc = lastFertilizedAtUtc,
            HarvestedAtUtc = harvestedAtUtc,
            HarvestedQuantity = harvestedQuantity
        };
        crop._careLog.AddRange(careLog);
        crop.RestoreVersion(version);
        return crop;
    }

    public bool IsOwnedBy(Guid learnerId) => OwnerId.Value == learnerId;

    // ---- Condition (derived) ----

    public GrowthStage StageAt(DateTime nowUtc, CropDefinition d) =>
        d.GrowthRule.Stage(Elapsed(nowUtc), d);

    public DateTime MaturesAtUtc(CropDefinition d) => PlantedAtUtc + d.MatureAfter;

    public bool IsReadyToHarvest(DateTime nowUtc, CropDefinition d) =>
        !IsHarvested && StageAt(nowUtc, d) == GrowthStage.Mature;

    // Rain counts as watering; hot days dry the soil twice as fast.
    public SoilMoisture MoistureAt(DateTime nowUtc, CropDefinition d, WeatherReading weather)
    {
        if (weather.Today == Weather.Rainy) return SoilMoisture.Wet;

        var lastWater = weather.LastRainUtc is { } rain && rain > LastWateredAtUtc && rain <= nowUtc
            ? rain
            : LastWateredAtUtc;
        var interval = weather.Today == Weather.Hot ? d.WaterInterval / 2 : d.WaterInterval;
        var dryFor = nowUtc - lastWater;

        return dryFor < interval / 2 ? SoilMoisture.Wet
             : dryFor < interval ? SoilMoisture.Moist
             : dryFor < interval * 2 ? SoilMoisture.Dry
             : SoilMoisture.Wilting;
    }

    // ---- Care decisions ----

    // Water is right only when the soil needs it. Wrong watering still happens (and is recorded).
    public CareOutcome Water(DateTime nowUtc, CropDefinition d, WeatherReading weather)
    {
        EnsureGrowing();
        var verdict = weather.Today == Weather.Rainy
            ? CareVerdict.WateredInRain
            : MoistureAt(nowUtc, d, weather) switch
            {
                SoilMoisture.Wilting => CareVerdict.RevivedWiltingPlant,
                SoilMoisture.Dry => CareVerdict.WateredDrySoil,
                SoilMoisture.Moist => CareVerdict.WateredMoistSoil,
                _ => CareVerdict.Overwatered
            };
        var correct = verdict is CareVerdict.WateredDrySoil or CareVerdict.RevivedWiltingPlant;

        LastWateredAtUtc = nowUtc;
        return Record(CareAction.Water, verdict, correct, nowUtc);
    }

    // Fertilizer helps a growing plant in damp soil, not a seed, not too often, not at harvest time.
    public CareOutcome Fertilize(DateTime nowUtc, CropDefinition d, WeatherReading weather)
    {
        EnsureGrowing();
        var stage = StageAt(nowUtc, d);
        var verdict =
            stage == GrowthStage.Seed ? CareVerdict.FertilizedSeed
            : stage == GrowthStage.Mature ? CareVerdict.FertilizedMatureCrop
            : LastFertilizedAtUtc is { } last && nowUtc - last < d.FertilizeInterval ? CareVerdict.FertilizedTooSoon
            : MoistureAt(nowUtc, d, weather) is SoilMoisture.Dry or SoilMoisture.Wilting ? CareVerdict.FertilizedDrySoil
            : CareVerdict.Fertilized;
        var correct = verdict == CareVerdict.Fertilized;

        LastFertilizedAtUtc = nowUtc;
        return Record(CareAction.Fertilize, verdict, correct, nowUtc);
    }

    // ---- Harvest ----

    // Yield is the catalog amount, less one per care mistake and one if the plant is wilting now.
    // Always at least 1. Only once, and only when mature.
    public HarvestYield Harvest(DateTime nowUtc, CropDefinition d, WeatherReading weather)
    {
        if (IsHarvested) throw new DomainException("This crop is already harvested.");
        if (StageAt(nowUtc, d) != GrowthStage.Mature) throw new DomainException("This crop is not mature yet.");

        var penalty = Mistakes + (MoistureAt(nowUtc, d, weather) == SoilMoisture.Wilting ? 1 : 0);
        var harvest = new HarvestYield(Math.Max(1, d.BaseYield - penalty), d.YieldUnit);

        HarvestedAtUtc = nowUtc;
        HarvestedQuantity = harvest.Quantity;
        Raise(new CropHarvested(Id, OwnerId, harvest));
        return harvest;
    }

    private TimeSpan Elapsed(DateTime nowUtc) =>
        (HarvestedAtUtc ?? nowUtc) - PlantedAtUtc is var t && t > TimeSpan.Zero ? t : TimeSpan.Zero;

    private void EnsureGrowing()
    {
        if (IsHarvested) throw new DomainException("This crop is already harvested.");
    }

    private CareOutcome Record(CareAction action, CareVerdict verdict, bool correct, DateTime nowUtc)
    {
        var outcome = new CareOutcome(action, verdict, correct);
        _careLog.Add(new CareRecord(action, verdict, correct, nowUtc));
        Raise(new CropCared(Id, OwnerId, outcome));
        return outcome;
    }
}
