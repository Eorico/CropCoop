using API.Extensions;
using API.Security;
using Application.Features.Learning.Commands.StartAttempt;
using Application.Features.Learning.Commands.SubmitDecision;
using Application.Features.Learning.DTOs;
using Application.Features.Learning.Queries.GetActivities;
using Application.Features.Learning.Queries.GetActivity;
using Application.Features.Learning.Queries.GetAttempt;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Learning activities: condition -> decision -> immediate feedback -> points.
// The client sends only the options picked; the server judges, explains and awards.
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class LearningController : ControllerBase
{
    private readonly ISender _sender;
    public LearningController(ISender sender) => _sender = sender;

    /// <summary>All learning activities (any signed-in user).</summary>
    [HttpGet("activities")]
    [ProducesResponseType<IReadOnlyList<ActivitySummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activities(CancellationToken ct) =>
        Ok(await _sender.Send(new GetActivitiesQuery(), ct));

    /// <summary>One activity with its decision points (no answers).</summary>
    [HttpGet("activities/{code}")]
    [ProducesResponseType<ActivityResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Activity(string code, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetActivityQuery(code), ct));

    /// <summary>Starts an attempt, or returns your unfinished one at this activity.
    /// With ?mode=challenge the server times the attempt and awards a medal for a fast, accurate finish.</summary>
    [HttpPost("activities/{code}/attempts")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<AttemptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartAttempt(string code, [FromQuery] string? mode, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new StartAttemptCommand(code,
            string.Equals(mode, "challenge", StringComparison.OrdinalIgnoreCase)), ct));

    /// <summary>Your attempt: answers so far, score and feedback.</summary>
    [HttpGet("attempts/{attemptId:guid}")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<AttemptResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Attempt(Guid attemptId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetAttemptQuery(attemptId), ct));

    /// <summary>Answers one decision point. Returns correctness, the explanation and points.</summary>
    [HttpPost("attempts/{attemptId:guid}/decisions")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<DecisionResultResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitDecision(Guid attemptId, DecisionRequest request, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(
            new SubmitDecisionCommand(attemptId, request.DecisionPointId, request.OptionIds ?? Array.Empty<string>()), ct));
}

/// <summary>The body of a decision: which decision point, and the option ids picked (in order for ordered steps).</summary>
public sealed record DecisionRequest(string DecisionPointId, IReadOnlyList<string>? OptionIds);
