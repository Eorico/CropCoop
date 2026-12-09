using Application.Features.Inventory.DTOs;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;

namespace Application.Features.Crops.DTOs;

public static class CropMapping
{
    public static CropDefinitionResponse ToResponse(this CropDefinition d) => new(
        d.Code, d.Name, d.SeedlingAfter.TotalHours, d.VegetativeAfter.TotalHours, d.MatureAfter.TotalHours,
        d.WaterInterval.TotalHours, d.BaseYield, d.YieldUnit, d.RequiredLevel);

    public static CropResponse ToResponse(this Crop c, CropDefinition d, DateTime nowUtc, WeatherReading weather) => new(
        c.Id.Value, c.PlotId.Value, c.CropCode, d.Name,
        c.StageAt(nowUtc, d).ToString(),
        c.IsHarvested ? "Harvested" : c.MoistureAt(nowUtc, d, weather).ToString(),
        weather.Today.ToString(),
        c.IsReadyToHarvest(nowUtc, d),
        c.PlantedAtUtc, c.MaturesAtUtc(d), c.LastWateredAtUtc, c.LastFertilizedAtUtc,
        c.HarvestedAtUtc, c.HarvestedQuantity, d.YieldUnit, c.Mistakes, nowUtc);

    public static CareResponse ToCareResponse(this CareOutcome o, int pointsAwarded, CropResponse crop,
        IReadOnlyList<ItemChangeResponse>? items = null) => new(
        o.Action.ToString(), o.IsCorrect, o.Verdict.ToString(), Common.CropFeedback.Explain(o.Verdict), pointsAwarded, crop,
        items ?? Array.Empty<ItemChangeResponse>());
}
