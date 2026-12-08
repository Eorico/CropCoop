using Application.Features.Crops.Commands.FertilizeCrop;
using Application.Features.Crops.Commands.HarvestCrop;
using Application.Features.Crops.Commands.PlantCrop;
using Application.Features.Crops.Commands.WaterCrop;
using Application.Features.Crops.Queries.GetCrop;
using FluentValidation;

namespace Application.Features.Crops.Validators;

public sealed class PlantCropCommandValidator : AbstractValidator<PlantCropCommand>
{
    public PlantCropCommandValidator()
    {
        RuleFor(x => x.PlotId).NotEmpty();
        RuleFor(x => x.CropCode).NotEmpty().MaximumLength(50);
    }
}

public sealed class WaterCropCommandValidator : AbstractValidator<WaterCropCommand>
{
    public WaterCropCommandValidator() => RuleFor(x => x.CropId).NotEmpty();
}

public sealed class FertilizeCropCommandValidator : AbstractValidator<FertilizeCropCommand>
{
    public FertilizeCropCommandValidator() => RuleFor(x => x.CropId).NotEmpty();
}

public sealed class HarvestCropCommandValidator : AbstractValidator<HarvestCropCommand>
{
    public HarvestCropCommandValidator() => RuleFor(x => x.CropId).NotEmpty();
}

public sealed class GetCropQueryValidator : AbstractValidator<GetCropQuery>
{
    public GetCropQueryValidator() => RuleFor(x => x.CropId).NotEmpty();
}
