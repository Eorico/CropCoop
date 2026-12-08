using Application.Features.Farms.Commands.UnlockPlot;
using FluentValidation;

namespace Application.Features.Farms.Validators;

public sealed class UnlockPlotCommandValidator : AbstractValidator<UnlockPlotCommand>
{
    public UnlockPlotCommandValidator() => RuleFor(x => x.PlotId).NotEmpty();
}
