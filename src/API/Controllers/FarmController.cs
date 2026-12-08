using API.Extensions;
using API.Security;
using Application.Features.Farms.Commands.CreateFarm;
using Application.Features.Farms.Commands.UnlockPlot;
using Application.Features.Farms.DTOs;
using Application.Features.Farms.Queries.GetMyFarm;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// A learner's own farm: create it once, read it, unlock plots with points.
[ApiController]
[Route("api/v1/farms")]
[Authorize(Policy = Policies.LearnerOnly)]
[Produces("application/json")]
public sealed class FarmController : ControllerBase
{
    private readonly ISender _sender;
    public FarmController(ISender sender) => _sender = sender;

    /// <summary>Creates the signed-in learner's farm (3×3 starter grid). 409 if one already exists.</summary>
    [HttpPost]
    [ProducesResponseType<FarmResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new CreateFarmCommand(), ct));

    /// <summary>The signed-in learner's farm. 404 until it is created.</summary>
    [HttpGet("me")]
    [ProducesResponseType<FarmResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetMyFarmQuery(), ct));

    /// <summary>Unlocks a plot once the learner's points reach its cost. Points are not spent.</summary>
    [HttpPost("me/plots/{plotId:guid}/unlock")]
    [ProducesResponseType<FarmResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UnlockPlot(Guid plotId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new UnlockPlotCommand(plotId), ct));
}
