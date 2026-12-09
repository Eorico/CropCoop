using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Application.Features.Farms.Common;
using Application.Features.Gamification.Common;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Domain.Common;
using Domain.Crops.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.PlantCrop;

public sealed class PlantCropCommandHandler : IRequestHandler<PlantCropCommand, Result<PlantCropResponse>>
{
    private readonly IFarmRepository _farms;
    private readonly ICropRepository _crops;
    private readonly ICropCatalog _catalog;
    private readonly InventoryService _inventory;
    private readonly ProgressionService _progression;
    private readonly IWeatherService _weather;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public PlantCropCommandHandler(IFarmRepository farms, ICropRepository crops, ICropCatalog catalog,
        InventoryService inventory, ProgressionService progression, IWeatherService weather, ICurrentUser currentUser,
        TimeProvider time)
    {
        _progression = progression;
        _farms = farms;
        _crops = crops;
        _catalog = catalog;
        _inventory = inventory;
        _weather = weather;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<PlantCropResponse>> Handle(PlantCropCommand cmd, CancellationToken ct)
    {
        var definition = _catalog.Find(cmd.CropCode);
        if (definition is null) return CropErrors.UnknownCrop(cmd.CropCode);

        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        if (definition.RequiredLevel > 1)
        {
            var allowed = await _progression.RequireLevelAsync(learnerId, definition.RequiredLevel, definition.Name, ct);
            if (allowed.IsFailure) return allowed.Error;
        }

        var farm = await _farms.GetByOwnerAsync(learnerId, ct);
        if (farm is null) return FarmErrors.FarmNotFound;

        var plot = farm.FindPlot(new PlotId(cmd.PlotId));
        if (plot is null) return FarmErrors.PlotNotFound;
        if (plot.Status == PlotStatus.Locked) return CropErrors.PlotLocked;
        if (plot.Status == PlotStatus.Occupied) return CropErrors.PlotOccupied;

        // Cheap early check; the real guarantee is the all-or-nothing use below.
        var hasSeed = _inventory.CheckHas(await _inventory.GetOrCreateAsync(learnerId, ct),
            definition.SeedItemCode, CropItems.SeedsPerPlanting);
        if (hasSeed.IsFailure) return hasSeed.Error;

        var now = _time.GetUtcNow().UtcDateTime;
        var crop = Crop.Plant(learnerId, farm.Id, plot.Id, definition, now);

        // 1. Claim the plot. The farm's version check stops two plantings taking one plot; a clash
        //    with a change to another plot is retried on a fresh copy.
        var claim = await ClaimPlotAsync(learnerId, plot.Id, crop.Id.Value, ct);
        if (claim.IsFailure) return claim.Error;

        // 2. Use the seed. If it ran out meanwhile, give the plot back.
        var operation = CropItems.PlantOperation(crop);
        var used = await _inventory.ApplyAsync(learnerId, operation,
            new[] { (definition.SeedItemCode, -CropItems.SeedsPerPlanting) }, ct);
        if (used.IsFailure)
        {
            await ReleasePlotAsync(learnerId, plot.Id, crop.Id.Value);
            return used.Error;
        }

        // 3. Save the crop. If that fails, return the seed and the plot.
        try
        {
            await _crops.AddAsync(crop, ct);
        }
        catch
        {
            await _inventory.ApplyAsync(learnerId, CropItems.Refund(operation),
                new[] { (definition.SeedItemCode, CropItems.SeedsPerPlanting) }, CancellationToken.None);
            await ReleasePlotAsync(learnerId, plot.Id, crop.Id.Value);
            throw;
        }

        return new PlantCropResponse(crop.ToResponse(definition, now, _weather.ReadingAt(now)),
            used.Value.ToResponse(_inventory));
    }

    private const int ClaimAttempts = 5;

    private async Task<Result<bool>> ClaimPlotAsync(LearnerId learnerId, PlotId plotId, Guid cropId, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var farm = (await _farms.GetByOwnerAsync(learnerId, ct))!;
            var plot = farm.FindPlot(plotId)!;
            if (plot.Status == PlotStatus.Locked) return CropErrors.PlotLocked;
            if (plot.Status == PlotStatus.Occupied) return CropErrors.PlotOccupied;

            farm.OccupyPlot(plotId, cropId);
            try
            {
                await _farms.UpdateAsync(farm, ct);
                return true;
            }
            catch (ConcurrencyConflictException) when (attempt < ClaimAttempts)
            {
                await Task.Delay(Random.Shared.Next(5, 20) * attempt, ct);
            }
        }
    }

    private async Task ReleasePlotAsync(LearnerId learnerId, PlotId plotId, Guid cropId)
    {
        var fresh = await _farms.GetByOwnerAsync(learnerId, CancellationToken.None);
        if (fresh?.FindPlot(plotId)?.OccupantId != cropId) return;
        fresh.ReleasePlot(plotId, cropId);
        await _farms.UpdateAsync(fresh, CancellationToken.None);
    }
}
