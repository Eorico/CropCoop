using Application.Features.Inventory.DTOs;

namespace Application.Features.Crops.DTOs;

public sealed record CropDefinitionResponse(
    string Code, string Name, double HoursToSeedling, double HoursToVegetative, double HoursToMature,
    double WaterIntervalHours, int BaseYield, string YieldUnit, int RequiredLevel);

// Everything the game client needs to draw a crop. Stage, moisture and readiness are worked out by
// the server at "now"; the client should not compute them itself.
public sealed record CropResponse(
    Guid Id, Guid PlotId, string CropCode, string CropName,
    string Stage, string Moisture, string Weather, bool IsReadyToHarvest,
    DateTime PlantedAtUtc, DateTime MaturesAtUtc, DateTime LastWateredAtUtc, DateTime? LastFertilizedAtUtc,
    DateTime? HarvestedAtUtc, int? HarvestedQuantity, string YieldUnit, int Mistakes, DateTime AsOfUtc);

public sealed record CareResponse(string Action, bool IsCorrect, string Verdict, string Feedback, int PointsAwarded,
    CropResponse Crop, IReadOnlyList<ItemChangeResponse> Items);

public sealed record PlantCropResponse(CropResponse Crop, IReadOnlyList<ItemChangeResponse> Items);

public sealed record HarvestResponse(int Quantity, string Unit, string Feedback, int PointsAwarded, CropResponse Crop,
    IReadOnlyList<ItemChangeResponse> Items);
