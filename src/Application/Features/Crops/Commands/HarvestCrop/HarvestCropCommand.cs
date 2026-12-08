using Application.Behaviors.Authorization;
using Application.Features.Crops.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Commands.HarvestCrop;

// Harvests a mature crop once. The yield is worked out by the server, never sent by the client.
public sealed record HarvestCropCommand(Guid CropId) : IRequest<Result<HarvestResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
