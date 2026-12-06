using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Identity.Commands.Login;

public sealed record LoginCommand(string Email, string Password) : IRequest<Result<AuthResponse>>;
