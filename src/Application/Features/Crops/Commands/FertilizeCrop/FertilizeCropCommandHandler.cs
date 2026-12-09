using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Application.Features.Inventory.Common;
using Application.Features.Inventory.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Crops.Commands.FertilizeCrop;

// Fertilizing uses one fertilizer, right or wrong: the decision was made and the fertilizer applied.
public sealed class FertilizeCropCommandHandler : IRequestHandler<FertilizeCropCommand, Result<CareResponse>>
{
    private readonly CropAccess _access;
    private readonly ICropRepository _crops;
    private readonly InventoryService _inventory;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly TimeProvider _time;

    public FertilizeCropCommandHandler(CropAccess access, ICropRepository crops, InventoryService inventory,
        IWeatherService weather, IPointsLedger ledger, TimeProvider time)
    {
        _access = access;
        _crops = crops;
        _inventory = inventory;
        _weather = weather;
        _ledger = ledger;
        _time = time;
    }

    public async Task<Result<CareResponse>> Handle(FertilizeCropCommand cmd, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(cmd.CropId, ct);
        if (loaded.IsFailure) return loaded.Error;
        var (crop, definition) = loaded.Value;
        if (crop.IsHarvested) return CropErrors.AlreadyHarvested;

        // Keyed by the care entry about to be written, so a retry of this same action can't use two.
        var operation = CropItems.FertilizeOperation(crop, crop.CareLog.Count);
        var used = await _inventory.ApplyAsync(crop.OwnerId, operation,
            new[] { (CropItems.Fertilizer, -CropItems.FertilizerPerUse) }, ct);
        if (used.IsFailure) return used.Error;

        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        var outcome = crop.Fertilize(now, definition, weather);
        try
        {
            await _crops.UpdateAsync(crop, ct);   // a parallel care action on the same crop gets 409
        }
        catch (ConcurrencyConflictException)
        {
            if (!used.Value.IsReplay)
                await _inventory.ApplyAsync(crop.OwnerId, CropItems.Refund(operation),
                    new[] { (CropItems.Fertilizer, CropItems.FertilizerPerUse) }, CancellationToken.None);
            throw;
        }

        var points = outcome.IsCorrect && await _ledger.AwardAsync(CropPoints.ForCare(crop, now), ct)
            ? CropPoints.CorrectCare : 0;
        return outcome.ToCareResponse(points, crop.ToResponse(definition, now, weather), used.Value.ToResponse(_inventory));
    }
}
