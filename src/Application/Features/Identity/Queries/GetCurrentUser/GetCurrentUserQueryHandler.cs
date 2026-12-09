using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Gamification.Common;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Queries.GetCurrentUser;

public sealed class GetCurrentUserQueryHandler : IRequestHandler<GetCurrentUserQuery, Result<MeResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ILearnerRepository _learners;
    private readonly ITeacherRepository _teachers;
    private readonly ISectionRepository _sections;
    private readonly ProgressionService _progression;

    public GetCurrentUserQueryHandler(ICurrentUser currentUser, ILearnerRepository learners,
        ITeacherRepository teachers, ISectionRepository sections, ProgressionService progression)
    {
        _progression = progression;
        _currentUser = currentUser;
        _learners = learners;
        _teachers = teachers;
        _sections = sections;
    }

    public async Task<Result<MeResponse>> Handle(GetCurrentUserQuery query, CancellationToken ct)
    {
        var id = _currentUser.UserId!.Value;

        if (_currentUser.Role == nameof(Role.Teacher))
        {
            var teacher = await _teachers.GetByIdAsync(new TeacherId(id), ct);
            return teacher is null
                ? IdentityErrors.AccountNotFound
                : new MeResponse(id, teacher.Name, teacher.Email.Value, nameof(Role.Teacher), null, null);
        }

        var learner = await _learners.GetByIdAsync(new LearnerId(id), ct);
        if (learner is null) return IdentityErrors.AccountNotFound;

        var section = await _sections.GetByIdAsync(learner.SectionId, ct);
        var sectionSummary = section is null ? null : new SectionSummary(section.Id.Value, section.Name);
        var standing = await _progression.StandingAsync(learner.Id, ct);
        return new MeResponse(id, learner.Name, learner.Email.Value, nameof(Role.Learner), sectionSummary, standing.Points,
            standing.Level.Number);
    }
}
