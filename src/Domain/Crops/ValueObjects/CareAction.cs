namespace Domain.Crops.ValueObjects;

public enum CareAction
{
    Water = 0,
    Fertilize = 1
}

// Why a care action was judged right or wrong. The Application layer turns this into feedback text.
public enum CareVerdict
{
    WateredDrySoil = 0,
    RevivedWiltingPlant = 1,
    WateredMoistSoil = 2,
    Overwatered = 3,
    WateredInRain = 4,
    Fertilized = 10,
    FertilizedSeed = 11,
    FertilizedTooSoon = 12,
    FertilizedDrySoil = 13,
    FertilizedMatureCrop = 14
}

public sealed record CareOutcome(CareAction Action, CareVerdict Verdict, bool IsCorrect);

// One entry in a crop's care history; mistakes lower the harvest.
public sealed record CareRecord(CareAction Action, CareVerdict Verdict, bool WasCorrect, DateTime AtUtc);
