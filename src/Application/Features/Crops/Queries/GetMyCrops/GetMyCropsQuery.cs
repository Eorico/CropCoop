using Application.Behaviors.Authorization;
using Application.Features.Crops.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Crops.Queries.GetMyCrops;

// The caller's crops still in the ground, with their condition right now. Not cached: it changes with time.
public sealed record GetMyCropsQuery : IRequest<IReadOnlyList<CropResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}
