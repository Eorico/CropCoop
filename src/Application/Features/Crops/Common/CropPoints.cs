using Domain.Crops.Entities;
using Domain.Gamification.ValueObjects;

namespace Application.Features.Crops.Common;

// Points for crop decisions, paid through the ledger. Source keys make each one payable once:
// every correct care entry in a crop's history, and each crop's harvest.
public static class CropPoints
{
    public const int CorrectCare = 2;
    public const int Harvest = 5;

    public static PointAward ForCare(Crop crop, DateTime nowUtc) => new(
        crop.OwnerId, CorrectCare, $"crop:{crop.Id.Value}:care:{crop.CareLog.Count - 1}",
        $"Crop care: {crop.CareLog[^1].Verdict}", nowUtc);

    public static PointAward ForHarvest(Crop crop, DateTime nowUtc) => new(
        crop.OwnerId, Harvest, $"crop:{crop.Id.Value}:harvest", $"Harvested {crop.CropCode}", nowUtc);
}
