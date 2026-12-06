using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Identity.Commands.RefreshToken;

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<Result<AuthResponse>>;
