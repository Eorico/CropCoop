using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Application.Features.Farms.Common;
using Domain.Common;
using Domain.Crops.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.PlantCrop;

public sealed class PlantCropCommandHandler : IRequestHandler<PlantCropCommand, Result<CropResponse>>
{
    private readonly IFarmRepository _farms;
    private readonly ICropRepository _crops;
    private readonly ICropCatalog _catalog;
    private readonly IWeatherService _weather;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public PlantCropCommandHandler(IFarmRepository farms, ICropRepository crops, ICropCatalog catalog,
        IWeatherService weather, ICurrentUser currentUser, TimeProvider time)
    {
        _farms = farms;
        _crops = crops;
        _catalog = catalog;
        _weather = weather;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<CropResponse>> Handle(PlantCropCommand cmd, CancellationToken ct)
    {
        var definition = _catalog.Find(cmd.CropCode);
        if (definition is null) return CropErrors.UnknownCrop(cmd.CropCode);

        var learnerId = new LearnerId(_currentUser.UserId!.Value);
        var farm = await _farms.GetByOwnerAsync(learnerId, ct);
        if (farm is null) return FarmErrors.FarmNotFound;

        var plot = farm.FindPlot(new PlotId(cmd.PlotId));
        if (plot is null) return FarmErrors.PlotNotFound;
        if (plot.Status == PlotStatus.Locked) return CropErrors.PlotLocked;
        if (plot.Status == PlotStatus.Occupied) return CropErrors.PlotOccupied;

        // Phase 5: planting will also use up one seed of this crop from the learner's inventory.
        var now = _time.GetUtcNow().UtcDateTime;
        var crop = Crop.Plant(learnerId, farm.Id, plot.Id, definition, now);

        // Claim the plot first: the farm's version check means only one planting wins a race.
        farm.OccupyPlot(plot.Id, crop.Id.Value);
        await _farms.UpdateAsync(farm, ct);

        try
        {
            await _crops.AddAsync(crop, ct);
        }
        catch
        {
            await ReleasePlotAsync(learnerId, plot.Id, crop.Id.Value, ct);   // undo the claim
            throw;
        }

        return crop.ToResponse(definition, now, _weather.ReadingAt(now));
    }

    private async Task ReleasePlotAsync(LearnerId learnerId, PlotId plotId, Guid cropId, CancellationToken ct)
    {
        var fresh = await _farms.GetByOwnerAsync(learnerId, CancellationToken.None);
        if (fresh?.FindPlot(plotId)?.OccupantId != cropId) return;
        fresh.ReleasePlot(plotId, cropId);
        await _farms.UpdateAsync(fresh, CancellationToken.None);
    }
}
