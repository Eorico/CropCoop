using Domain.Crops.Entities;

namespace Application.Features.Crops.Common;

// Items the crop actions use, and the inventory operation keys that make each use or gain happen once.
public static class CropItems
{
    public const string Fertilizer = "fertilizer";
    public const int FertilizerPerUse = 1;
    public const int SeedsPerPlanting = 1;

    public static string PlantOperation(Crop crop) => $"crop:{crop.Id.Value}:plant";
    public static string FertilizeOperation(Crop crop, int careIndex) => $"crop:{crop.Id.Value}:fertilize:{careIndex}";
    public static string HarvestOperation(Crop crop) => $"crop:{crop.Id.Value}:harvest";
    public static string Refund(string operationKey) => $"{operationKey}:refund";
}
