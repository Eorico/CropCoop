using MediatR;

namespace Application.Features.Identity.Commands.Logout;

// Signs out the login the refresh token belongs to (revokes its whole family).
public sealed record LogoutCommand(string RefreshToken) : IRequest;
