using Application.Behaviors.Authorization;
using Application.Features.Crops.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.PlantCrop;

// Plants a catalog crop on an empty, unlocked plot of the caller's own farm.
public sealed record PlantCropCommand(Guid PlotId, string CropCode) : IRequest<Result<CropResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
