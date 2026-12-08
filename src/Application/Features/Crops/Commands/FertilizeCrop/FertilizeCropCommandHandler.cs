using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Crops.Commands.FertilizeCrop;

public sealed class FertilizeCropCommandHandler : IRequestHandler<FertilizeCropCommand, Result<CareResponse>>
{
    private readonly CropAccess _access;
    private readonly ICropRepository _crops;
    private readonly IWeatherService _weather;
    private readonly IPointsLedger _ledger;
    private readonly TimeProvider _time;

    public FertilizeCropCommandHandler(CropAccess access, ICropRepository crops, IWeatherService weather,
        IPointsLedger ledger, TimeProvider time)
    {
        _access = access;
        _crops = crops;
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

        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        var outcome = crop.Fertilize(now, definition, weather);
        await _crops.UpdateAsync(crop, ct);   // a parallel care action on the same crop gets 409

        var points = outcome.IsCorrect && await _ledger.AwardAsync(CropPoints.ForCare(crop, now), ct)
            ? CropPoints.CorrectCare : 0;
        return outcome.ToCareResponse(points, crop.ToResponse(definition, now, weather));
    }
}
