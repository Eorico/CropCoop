using API.Extensions;
using API.Security;
using Application.Features.Poultry.Commands.Chickens;
using Application.Features.Poultry.Commands.CoopCare;
using Application.Features.Poultry.DTOs;
using Application.Features.Poultry.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// The poultry loop. Every action is judged on the server from trusted timestamps; the client sends
// only which bird and (for feeding) which feed.
[ApiController]
[Route("api/v1/poultry")]
[Produces("application/json")]
public sealed class PoultryController : ControllerBase
{
    private readonly ISender _sender;
    public PoultryController(ISender sender) => _sender = sender;

    /// <summary>The breeds that exist (any signed-in user).</summary>
    [HttpGet("breeds")]
    [ProducesResponseType<IReadOnlyList<BreedResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Breeds(CancellationToken ct) => Ok(await _sender.Send(new GetBreedsQuery(), ct));

    /// <summary>Builds your coop (once, from level 2) with a starter supply of feed.</summary>
    [HttpPost("coop")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CoopBuiltResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BuildCoop(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new BuildCoopCommand(), ct));

    /// <summary>Your coop and every bird's current condition.</summary>
    [HttpGet("coop")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CoopResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MyCoop(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetMyCoopQuery(), ct));

    /// <summary>Cleans the coop (a judged decision: right only when it is dirty).</summary>
    [HttpPost("coop/clean")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PoultryCareResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CleanCoop(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new CleanCoopCommand(), ct));

    /// <summary>Today's feed ration for the birds in your coop (once per UTC day; retries return the same).</summary>
    [HttpPost("coop/ration")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<FeedRationResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ration(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new ClaimFeedRationCommand(), ct));

    /// <summary>Brings a chick of a breed into your coop, if there is room.</summary>
    [HttpPost("chickens")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<ChickenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Acquire([FromBody] AcquireChickenCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    /// <summary>Inspects one of your birds.</summary>
    [HttpGet("chickens/{id:guid}")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<ChickenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetChickenQuery(id), ct));

    /// <summary>Feeds a bird the feed you choose (uses one serving).</summary>
    [HttpPost("chickens/{id:guid}/feed")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PoultryCareResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Feed(Guid id, [FromBody] FeedRequest body, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new FeedChickenCommand(id, body.FeedItemCode), ct));

    /// <summary>Gives a bird fresh water.</summary>
    [HttpPost("chickens/{id:guid}/water")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PoultryCareResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Water(Guid id, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new WaterChickenCommand(id), ct));

    /// <summary>Collects a bird's ready eggs into your inventory (a point per egg; once).</summary>
    [HttpPost("chickens/{id:guid}/collect")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CollectEggsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Collect(Guid id, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new CollectEggsCommand(id), ct));
}

public sealed record FeedRequest(string FeedItemCode);
