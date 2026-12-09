using API.Extensions;
using API.Security;
using Application.Features.Missions.Commands;
using Application.Features.Missions.DTOs;
using Application.Features.Missions.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Teachers assign missions to their own sections; learners in the section see their progress and
// hand a mission in once every goal is met. Another teacher's section or mission reads as 404.
[ApiController]
[Route("api/v1")]
[Produces("application/json")]
public sealed class MissionsController : ControllerBase
{
    private readonly ISender _sender;
    public MissionsController(ISender sender) => _sender = sender;

    public sealed record AssignMissionRequest(string Title, string? Description, IReadOnlyList<GoalRequest> Goals,
        int RewardPoints, DateTime? DueAtUtc);

    /// <summary>Assigns a mission to one of your sections. Only work done from now on counts.</summary>
    [HttpPost("teacher/sections/{sectionId:guid}/missions")]
    [Authorize(Policy = Policies.TeacherOnly)]
    [ProducesResponseType<TeacherMissionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Assign(Guid sectionId, AssignMissionRequest body, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new AssignMissionCommand(sectionId, body.Title, body.Description,
            body.Goals ?? Array.Empty<GoalRequest>(), body.RewardPoints, body.DueAtUtc), ct));

    /// <summary>Your section's missions, newest first, with how many learners completed each.</summary>
    [HttpGet("teacher/sections/{sectionId:guid}/missions")]
    [Authorize(Policy = Policies.TeacherOnly)]
    [ProducesResponseType<IReadOnlyList<TeacherMissionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SectionMissions(Guid sectionId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetSectionMissionsQuery(sectionId), ct));

    /// <summary>Closes a mission: no new completions. Completed ones keep their points.</summary>
    [HttpPost("teacher/missions/{missionId:guid}/close")]
    [Authorize(Policy = Policies.TeacherOnly)]
    [ProducesResponseType<TeacherMissionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(Guid missionId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new CloseMissionCommand(missionId), ct));

    /// <summary>Missions assigned to your section, with your progress on each.</summary>
    [HttpGet("missions")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<IReadOnlyList<MissionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyMissions(CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetMyMissionsQuery(), ct));

    /// <summary>Hands in a mission whose goals are all met (once, for its points). Safe to retry.</summary>
    [HttpPost("missions/{missionId:guid}/complete")]
    [Authorize(Policy = Policies.LearnerOnly)]
    [ProducesResponseType<CompleteMissionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(Guid missionId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new CompleteMissionCommand(missionId), ct));
}
