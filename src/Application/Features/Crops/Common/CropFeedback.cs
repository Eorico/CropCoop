using Domain.Crops.ValueObjects;

namespace Application.Features.Crops.Common;

// The explanation shown to the learner after each care decision.
// Kept as one table so it can move into catalog content later (Phase 4A) without touching handlers.
public static class CropFeedback
{
    private static readonly IReadOnlyDictionary<CareVerdict, string> Text = new Dictionary<CareVerdict, string>
    {
        [CareVerdict.WateredDrySoil] = "Good call. The soil was dry, so the plant needed water.",
        [CareVerdict.RevivedWiltingPlant] = "Right action, a bit late: the plant was wilting. Check the soil more often so it never dries out this far.",
        [CareVerdict.WateredMoistSoil] = "Not yet. The soil was still moist. Water when the top of the soil feels dry.",
        [CareVerdict.Overwatered] = "Too much water. The soil was already wet, and soggy soil can rot the roots.",
        [CareVerdict.WateredInRain] = "It is raining, so the plant is already getting water. Extra watering can drown the roots.",
        [CareVerdict.Fertilized] = "Good timing. A growing plant in damp soil can use the nutrients.",
        [CareVerdict.FertilizedSeed] = "Too early. A seed has no roots yet to take up fertilizer. Wait for the seedling stage.",
        [CareVerdict.FertilizedTooSoon] = "Too soon after the last feeding. Too much fertilizer can burn the roots.",
        [CareVerdict.FertilizedDrySoil] = "Water first. Fertilizer on dry soil can burn the roots.",
        [CareVerdict.FertilizedMatureCrop] = "Not needed. The crop is already mature; it is time to harvest, not feed.",
    };

    public static string Explain(CareVerdict verdict) => Text[verdict];

    public static string ForHarvest(int quantity, string unit, int mistakes) => mistakes == 0
        ? $"Well done! Careful growing gave a full harvest of {quantity} {unit}."
        : $"You harvested {quantity} {unit}. {mistakes} care mistake(s) lowered the yield.";
}
