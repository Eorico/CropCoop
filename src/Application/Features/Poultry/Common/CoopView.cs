using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Services;
using Application.Features.Poultry.DTOs;
using Domain.Poultry.Entities;

namespace Application.Features.Poultry.Common;

// Builds the coop view (coop + every bird's current condition) for responses.
public sealed class CoopView
{
    private readonly IChickenRepository _chickens;
    private readonly IBreedCatalog _breeds;
    private readonly IWeatherService _weather;

    public CoopView(IChickenRepository chickens, IBreedCatalog breeds, IWeatherService weather)
    {
        _chickens = chickens;
        _breeds = breeds;
        _weather = weather;
    }

    public async Task<CoopResponse> BuildAsync(Coop coop, DateTime nowUtc, CancellationToken ct)
    {
        var weather = _weather.ReadingAt(nowUtc);
        var birds = (await _chickens.ListByOwnerAsync(coop.OwnerId, ct))
            .Where(c => c.CoopId == coop.Id)
            .OrderBy(c => c.AcquiredAtUtc)
            .Select(c => (Chicken: c, Breed: _breeds.Find(c.BreedCode)))
            .Where(x => x.Breed is not null)
            .Select(x => x.Chicken.ToResponse(x.Breed!, nowUtc, weather))
            .ToList();
        return coop.ToResponse(birds, nowUtc, weather);
    }
}
