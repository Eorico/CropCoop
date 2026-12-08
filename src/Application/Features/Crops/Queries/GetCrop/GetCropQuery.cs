using Application.Behaviors.Authorization;
using Application.Features.Crops.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Queries.GetCrop;

// Inspect one crop: stage, soil moisture, weather and whether it is ready to harvest.
public sealed record GetCropQuery(Guid CropId) : IRequest<Result<CropResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
