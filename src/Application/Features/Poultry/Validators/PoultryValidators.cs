using Application.Features.Poultry.Commands.Chickens;
using Application.Features.Poultry.Queries;
using FluentValidation;

namespace Application.Features.Poultry.Validators;

public sealed class AcquireChickenCommandValidator : AbstractValidator<AcquireChickenCommand>
{
    public AcquireChickenCommandValidator()
    {
        RuleFor(x => x.BreedCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).MaximumLength(40);
    }
}

public sealed class FeedChickenCommandValidator : AbstractValidator<FeedChickenCommand>
{
    public FeedChickenCommandValidator()
    {
        RuleFor(x => x.ChickenId).NotEmpty();
        RuleFor(x => x.FeedItemCode).NotEmpty().MaximumLength(50);
    }
}

public sealed class WaterChickenCommandValidator : AbstractValidator<WaterChickenCommand>
{
    public WaterChickenCommandValidator() => RuleFor(x => x.ChickenId).NotEmpty();
}

public sealed class CollectEggsCommandValidator : AbstractValidator<CollectEggsCommand>
{
    public CollectEggsCommandValidator() => RuleFor(x => x.ChickenId).NotEmpty();
}

public sealed class GetChickenQueryValidator : AbstractValidator<GetChickenQuery>
{
    public GetChickenQueryValidator() => RuleFor(x => x.ChickenId).NotEmpty();
}
