using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Domain.Common;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.HarvestCrop;

public sealed class HarvestCropCommandHandler : IRequestHandler<HarvestCropCommand, Result<HarvestResponse>>
{
    private const int ReleaseAttempts = 3;

    private readonly CropAccess _access;
    private readonly ICropRepository _crops;
    private readonly IFarmRepository _farms;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly InventoryService _inventory;
    private readonly TimeProvider _time;

    public HarvestCropCommandHandler(CropAccess access, ICropRepository crops, IFarmRepository farms,
        IWeatherService weather, IPointsLedger ledger, InventoryService inventory, TimeProvider time)
    {
        _access = access;
        _crops = crops;
        _farms = farms;
        _weather = weather;
        _ledger = ledger;
        _inventory = inventory;
        _time = time;
    }

    public async Task<Result<HarvestResponse>> Handle(HarvestCropCommand cmd, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(cmd.CropId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var (crop, definition) = loaded.Value;

        var now = _time.GetUtcNow().UtcDateTime;
        if (crop.IsHarvested) return CropErrors.AlreadyHarvested;
        if (crop.StageAt(now, definition) != GrowthStage.Mature) return CropErrors.NotMature(crop.MaturesAtUtc(definition));

        var weather = _weather.ReadingAt(now);
        var harvest = crop.Harvest(now, definition, weather);

        // The crop's version check is what stops a double harvest: a second, parallel request gets 409.
        await _crops.UpdateAsync(crop, ct);
        await FreePlotAsync(crop, ct);

        var points = await _ledger.AwardAsync(CropPoints.ForHarvest(crop, now), ct) ? CropPoints.Harvest : 0;

        // The produce, plus some seeds to plant again, go to the inventory once (keyed by the crop).
        var gains = new List<(string, int)> { (definition.ProduceItemCode, harvest.Quantity) };
        if (definition.SeedsReturnedOnHarvest > 0) gains.Add((definition.SeedItemCode, definition.SeedsReturnedOnHarvest));
        var stored = await _inventory.ApplyAsync(crop.OwnerId, CropItems.HarvestOperation(crop), gains, ct);
        var items = stored.IsSuccess ? stored.Value.ToResponse(_inventory) : Array.Empty<ItemChangeResponse>();

        return new HarvestResponse(harvest.Quantity, harvest.Unit,
            CropFeedback.ForHarvest(harvest.Quantity, harvest.Unit, crop.Mistakes), points,
            crop.ToResponse(definition, now, weather), items);
    }

    // The crop is already harvested, so the plot must be freed even if the farm changed meanwhile.
    private async Task FreePlotAsync(Crop crop, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var farm = await _farms.GetByOwnerAsync(crop.OwnerId, ct);
            if (farm?.FindPlot(crop.PlotId)?.OccupantId != crop.Id.Value) return;

            farm.ReleasePlot(crop.PlotId, crop.Id.Value);
            try
            {
                await _farms.UpdateAsync(farm, ct);
                return;
            }
            catch (ConcurrencyConflictException) when (attempt < ReleaseAttempts)
            {
                // someone else saved the farm; reload and try again
            }
        }
    }
}
