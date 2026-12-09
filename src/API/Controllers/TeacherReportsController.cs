using API.Extensions;
using API.Security;
using Application.Features.Reporting.Common;
using Application.Features.Reporting.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Read-only monitoring for teachers, limited to their own sections: another teacher's section or
// learner always reads as 404.
[ApiController]
[Route("api/v1/teacher")]
[Authorize(Policy = Policies.TeacherOnly)]
[Produces("application/json")]
public sealed class TeacherReportsController : ControllerBase
{
    private readonly ISender _sender;
    public TeacherReportsController(ISender sender) => _sender = sender;

    /// <summary>Class report: each learner's points, level, accuracy, missions and badges (ranked by
    /// points), plus per-activity and per-mission rollups. Cached for up to 30 seconds.</summary>
    [HttpGet("sections/{sectionId:guid}/report")]
    [ProducesResponseType<SectionReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SectionReport(Guid sectionId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetSectionReportQuery(sectionId), ct));

    /// <summary>One learner's progress: activity scores, recent attempts with right and wrong
    /// answers, missions and badges. Always current.</summary>
    [HttpGet("learners/{learnerId:guid}/progress")]
    [ProducesResponseType<LearnerProgressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> LearnerProgress(Guid learnerId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetLearnerProgressQuery(learnerId), ct));
}
