using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Domain.Common;
using Domain.Poultry.Entities;
using Domain.Poultry.ValueObjects;

namespace Application.Features.Poultry.Common;

// Loads a bird the caller owns, with its breed. Someone else's bird looks like "not found".
public sealed class ChickenAccess
{
    private readonly IChickenRepository _chickens;
    private readonly IBreedCatalog _breeds;
    private readonly ICurrentUser _currentUser;

    public ChickenAccess(IChickenRepository chickens, IBreedCatalog breeds, ICurrentUser currentUser)
    {
        _chickens = chickens;
        _breeds = breeds;
        _currentUser = currentUser;
    }

    public async Task<Result<OwnedChicken>> LoadAsync(Guid chickenId, CancellationToken ct)
    {
        var chicken = await _chickens.GetByIdAsync(new ChickenId(chickenId), ct);
        if (chicken is null || !chicken.IsOwnedBy(_currentUser.UserId!.Value)) return PoultryErrors.ChickenNotFound;

        var breed = _breeds.Find(chicken.BreedCode);
        if (breed is null) return PoultryErrors.UnknownBreed(chicken.BreedCode);
        return new OwnedChicken(chicken, breed);
    }
}

public sealed record OwnedChicken(Chicken Chicken, BreedDefinition Breed);
