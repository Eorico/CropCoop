using API.Extensions;
using API.Security;
using Application.Features.Gamification.Commands.ClaimBadge;
using Application.Features.Gamification.Commands.ClaimReward;
using Application.Features.Gamification.DTOs;
using Application.Features.Gamification.Queries.GetBadges;
using Application.Features.Gamification.Queries.GetLevels;
using Application.Features.Gamification.Queries.GetMyPoints;
using Application.Features.Gamification.Queries.GetPointsHistory;
using Application.Features.Gamification.Queries.GetRewards;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Points are earned only through activities (no endpoint adds them). These endpoints read the
// ledger, show levels, and claim the rewards that progress unlocks.
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class GamificationController : ControllerBase
{
    private readonly ISender _sender;
    public GamificationController(ISender sender) => _sender = sender;

    /// <summary>Your points (from the ledger) and level.</summary>
    [HttpGet("points/me")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PointsSummaryResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyPoints(CancellationToken ct) =>
        Ok(await _sender.Send(new GetMyPointsQuery(), ct));

    /// <summary>Every point you have earned and why, newest first.</summary>
    [HttpGet("points/me/history")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<PointsHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> MyHistory([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _sender.Send(new GetPointsHistoryQuery(page, pageSize), ct));

    /// <summary>The level thresholds (any signed-in user).</summary>
    [HttpGet("levels")]
    [ProducesResponseType<IReadOnlyList<LevelResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Levels(CancellationToken ct) =>
        Ok(await _sender.Send(new GetLevelsQuery(), ct));

    /// <summary>Every reward, with whether it is Locked, Available or Claimed for you.</summary>
    [HttpGet("rewards")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<IReadOnlyList<RewardResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Rewards(CancellationToken ct) =>
        Ok(await _sender.Send(new GetRewardsQuery(), ct));

    /// <summary>Claims an unlocked reward (once). Points are not spent. Safe to retry.</summary>
    [HttpPost("rewards/{code}/claim")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<ClaimRewardResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Claim(string code, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new ClaimRewardCommand(code), ct));

    /// <summary>Every badge, with your progress toward it: Locked, Earned (claim it) or Claimed.</summary>
    [HttpGet("badges")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<IReadOnlyList<BadgeResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Badges(CancellationToken ct) =>
        Ok(await _sender.Send(new GetBadgesQuery(), ct));

    /// <summary>Claims a badge whose goals you have met, once, for its points. Safe to retry.</summary>
    [HttpPost("badges/{code}/claim")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<ClaimBadgeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClaimBadge(string code, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new ClaimBadgeCommand(code), ct));
}
