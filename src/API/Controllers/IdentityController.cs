using API.Configuration;
using API.Extensions;
using Application.Features.Identity.Commands.Login;
using Application.Features.Identity.Commands.Logout;
using Application.Features.Identity.Commands.RefreshToken;
using Application.Features.Identity.Commands.Register;
using Application.Features.Identity.Commands.RegisterTeacher;
using Application.Features.Identity.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

// Sign-up, sign-in and token endpoints. Anonymous by design, and tightly rate-limited per IP.
[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitOptions.AuthPolicy)]
[Produces("application/json")]
public sealed class IdentityController : ControllerBase
{
    private readonly ISender _sender;
    public IdentityController(ISender sender) => _sender = sender;

    /// <summary>Learner sign-up with email, password and a section join code.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Register(RegisterCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    /// <summary>Teacher sign-up; requires the teacher invite code.</summary>
    [HttpPost("register/teacher")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RegisterTeacher(RegisterTeacherCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    /// <summary>Swaps a refresh token for a new token pair. Each refresh token works once.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(RefreshTokenCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    /// <summary>Ends the login the refresh token belongs to.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(LogoutCommand command, CancellationToken ct)
    {
        await _sender.Send(command, ct);
        return NoContent();
    }
}
