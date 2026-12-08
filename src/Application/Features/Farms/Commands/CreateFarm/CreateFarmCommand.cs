using Application.Behaviors.Authorization;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Commands.CreateFarm;

// A learner creates their one starting farm. The owner is always the caller.
public sealed record CreateFarmCommand : IRequest<Result<FarmResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
