using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Abstractions.Services;
using Application.Features.Crops.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Queries.GetMyCrops;

public sealed class GetMyCropsQueryHandler : IRequestHandler<GetMyCropsQuery, IReadOnlyList<CropResponse>>
{
    private readonly ICropRepository _crops;
    private readonly ICropCatalog _catalog;
    private readonly IWeatherService _weather;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public GetMyCropsQueryHandler(ICropRepository crops, ICropCatalog catalog, IWeatherService weather,
        ICurrentUser currentUser, TimeProvider time)
    {
        _crops = crops;
        _catalog = catalog;
        _weather = weather;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<IReadOnlyList<CropResponse>> Handle(GetMyCropsQuery query, CancellationToken ct)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var weather = _weather.ReadingAt(now);
        var crops = await _crops.ListActiveByOwnerAsync(new LearnerId(_currentUser.UserId!.Value), ct);

        return crops
            .Select(c => (Crop: c, Definition: _catalog.Find(c.CropCode)))
            .Where(x => x.Definition is not null)
            .Select(x => x.Crop.ToResponse(x.Definition!, now, weather))
            .ToList();
    }
}
