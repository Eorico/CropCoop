using Application.Behaviors.Authorization;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Queries.GetSectionLearners;

// Roster of one section. Only the teacher who owns the section may read it.
public sealed record GetSectionLearnersQuery(Guid SectionId)
    : IRequest<Result<IReadOnlyList<SectionLearnerResponse>>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}
