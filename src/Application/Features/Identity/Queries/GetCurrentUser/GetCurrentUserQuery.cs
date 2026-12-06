using Application.Behaviors.Authorization;
using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Identity.Queries.GetCurrentUser;

// The signed-in user's own profile. Identity comes from the token, so it can only ever be "me".
public sealed record GetCurrentUserQuery : IRequest<Result<MeResponse>>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => Array.Empty<string>();
}
