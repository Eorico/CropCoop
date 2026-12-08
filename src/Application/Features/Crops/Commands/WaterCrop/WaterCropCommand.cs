using Application.Behaviors.Authorization;
using Application.Features.Crops.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.WaterCrop;

// A care decision: the server judges it against the crop's current condition and explains why.
public sealed record WaterCropCommand(Guid CropId) : IRequest<Result<CareResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
