using Domain.Common;

namespace Application.Features.Crops.Common;

public static class CropErrors
{
    public static Error UnknownCrop(string code) =>
        Error.NotFound("Crop.UnknownType", $"There is no crop called '{code}' in the catalog.");

    public static readonly Error CropNotFound =
        Error.NotFound("Crop.NotFound", "That crop is not on your farm.");

    public static readonly Error PlotLocked =
        Error.Conflict("Crop.PlotLocked", "That plot is still locked. Unlock it before planting.");

    public static readonly Error PlotOccupied =
        Error.Conflict("Crop.PlotOccupied", "Something is already growing on that plot.");

    public static readonly Error AlreadyHarvested =
        Error.Conflict("Crop.AlreadyHarvested", "This crop has already been harvested.");

    public static Error NotMature(DateTime maturesAtUtc) =>
        new("Crop.NotMature", $"This crop is not ready to harvest yet. It matures at {maturesAtUtc:u}.");
}
