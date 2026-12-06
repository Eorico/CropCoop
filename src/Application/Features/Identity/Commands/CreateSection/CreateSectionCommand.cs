using Application.Behaviors.Authorization;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Commands.CreateSection;

// A teacher creates a section; learners join it with the returned join code.
public sealed record CreateSectionCommand(string Name) : IRequest<Result<SectionResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Teacher) };
}
