using API.Extensions;
using Application.Features.Identity.DTOs;
using Application.Features.Identity.Queries.GetCurrentUser;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/v1/me")]
[Produces("application/json")]
public sealed class MeController : ControllerBase
{
    private readonly ISender _sender;
    public MeController(ISender sender) => _sender = sender;

    /// <summary>The signed-in user's profile (and section and points, for learners).</summary>
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetCurrentUserQuery(), ct));
}
