using Application.Behaviors.Authorization;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Queries.GetMyFarm;

// The caller's own farm. There is no farm id to pass, so no one can ask for another learner's.
public sealed record GetMyFarmQuery : IRequest<Result<FarmResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
