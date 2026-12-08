using Application.Behaviors.Authorization;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Commands.UnlockPlot;

// Unlocks a plot on the caller's own farm once they have enough points.
public sealed record UnlockPlotCommand(Guid PlotId) : IRequest<Result<FarmResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
