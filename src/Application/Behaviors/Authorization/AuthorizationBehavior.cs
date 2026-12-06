using Application.Abstractions.Security;
using MediatR;

namespace Application.Behaviors.Authorization;

// Role check for requests marked IAuthorizedRequest. Unmarked requests pass straight through.
public sealed class AuthorizationBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    private readonly ICurrentUser _currentUser;
    public AuthorizationBehavior(ICurrentUser currentUser) => _currentUser = currentUser;

    public async Task<TResponse> Handle(TRequest request,
        RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is IAuthorizedRequest authorized)
        {
            if (!_currentUser.IsAuthenticated)
                throw new UnauthorizedAccessException("Authentication is required.");   // HTTP 401

            var roles = authorized.RequiredRoles;
            if (roles.Count != 0 && !roles.Contains(_currentUser.Role ?? string.Empty, StringComparer.Ordinal))
                throw new ForbiddenAccessException("You do not have access to this action.");   // HTTP 403
        }

        return await next();
    }
}
