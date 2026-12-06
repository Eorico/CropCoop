using Application.Behaviors.Authorization;
using Application.Features.Identity.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Queries.GetMySections;

public sealed record GetMySectionsQuery : IRequest<IReadOnlyList<SectionResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}
