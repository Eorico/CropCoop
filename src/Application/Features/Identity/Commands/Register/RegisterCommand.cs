using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Identity.Commands.Register;

// Learner self-sign-up with email + password, joining a teacher's section by its join code.
public sealed record RegisterCommand(
    string Name,
    string Email,
    string Password,
    string SectionCode) : IRequest<Result<AuthResponse>>;
