using API.Extensions;
using API.Security;
using Application.Features.Identity.Commands.CreateSection;
using Application.Features.Identity.DTOs;
using Application.Features.Identity.Queries.GetMySections;
using Application.Features.Identity.Queries.GetSectionLearners;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Teachers manage their own sections. Another teacher's section always reads as 404.
[ApiController]
[Route("api/v1/teacher/sections")]
[Authorize(Policy = Policies.TeacherOnly)]
[Produces("application/json")]
public sealed class TeacherSectionsController : ControllerBase
{
    private readonly ISender _sender;
    public TeacherSectionsController(ISender sender) => _sender = sender;

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<SectionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await _sender.Send(new GetMySectionsQuery(), ct));

    /// <summary>Creates a section and returns the join code learners sign up with.</summary>
    [HttpPost]
    [ProducesResponseType<SectionResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateSectionCommand command, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(command, ct));

    [HttpGet("{sectionId:guid}/learners")]
    [ProducesResponseType<IReadOnlyList<SectionLearnerResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Learners(Guid sectionId, CancellationToken ct) =>
        this.OkOrProblem(await _sender.Send(new GetSectionLearnersQuery(sectionId), ct));
}
