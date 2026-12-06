using Application.Features.Identity.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Identity.Commands.RegisterTeacher;

// Teacher sign-up, gated by the invite code from configuration (Identity:TeacherInviteCode).
public sealed record RegisterTeacherCommand(
    string Name,
    string Email,
    string Password,
    string InviteCode) : IRequest<Result<AuthResponse>>;
