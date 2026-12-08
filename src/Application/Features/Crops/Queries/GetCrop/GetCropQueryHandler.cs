using Application.Abstractions.Services;
using Application.Features.Crops.Common;
using Application.Features.Crops.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Crops.Queries.GetCrop;

public sealed class GetCropQueryHandler : IRequestHandler<GetCropQuery, Result<CropResponse>>
{
    private readonly CropAccess _access;
    private readonly IWeatherService _weather;
    private readonly TimeProvider _time;

    public GetCropQueryHandler(CropAccess access, IWeatherService weather, TimeProvider time)
    {
        _access = access;
        _weather = weather;
        _time = time;
    }

    public async Task<Result<CropResponse>> Handle(GetCropQuery query, CancellationToken ct)
    {
        var loaded = await _access.LoadAsync(query.CropId, ct);
        if (loaded.IsFailure) return loaded.Error;

        var now = _time.GetUtcNow().UtcDateTime;
        return loaded.Value.Crop.ToResponse(loaded.Value.Definition, now, _weather.ReadingAt(now));
    }
}
