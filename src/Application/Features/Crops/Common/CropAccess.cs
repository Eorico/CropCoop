using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Domain.Common;
using Domain.Crops.Entities;
using Domain.Crops.ValueObjects;

namespace Application.Features.Crops.Common;

// Loads a crop the caller owns, with its catalog entry. Someone else's crop looks like "not found".
public sealed class CropAccess
{
    private readonly ICropRepository _crops;
    private readonly ICropCatalog _catalog;
    private readonly ICurrentUser _currentUser;

    public CropAccess(ICropRepository crops, ICropCatalog catalog, ICurrentUser currentUser)
    {
        _crops = crops;
        _catalog = catalog;
        _currentUser = currentUser;
    }

    public async Task<Result<OwnedCrop>> LoadAsync(Guid cropId, CancellationToken ct)
    {
        var crop = await _crops.GetByIdAsync(new CropId(cropId), ct);
        if (crop is null || !crop.IsOwnedBy(_currentUser.UserId!.Value)) return CropErrors.CropNotFound;

        var definition = _catalog.Find(crop.CropCode);
        if (definition is null) return CropErrors.UnknownCrop(crop.CropCode);

        return new OwnedCrop(crop, definition);
    }
}

public sealed record OwnedCrop(Crop Crop, CropDefinition Definition);
