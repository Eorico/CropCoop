using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Identity.Common;
using Application.Features.Identity.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Queries.GetSectionLearners;

public sealed class GetSectionLearnersQueryHandler
    : IRequestHandler<GetSectionLearnersQuery, Result<IReadOnlyList<SectionLearnerResponse>>>
{
    private readonly ISectionRepository _sections;
    private readonly ILearnerRepository _learners;
    private readonly ICurrentUser _currentUser;

    public GetSectionLearnersQueryHandler(ISectionRepository sections, ILearnerRepository learners,
        ICurrentUser currentUser)
    {
        _sections = sections;
        _learners = learners;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<SectionLearnerResponse>>> Handle(
        GetSectionLearnersQuery query, CancellationToken ct)
    {
        var section = await _sections.GetByIdAsync(new SectionId(query.SectionId), ct);

        // Another teacher's section looks exactly like a missing one, so ids can't be probed.
        if (section is null || !section.IsOwnedBy(_currentUser.UserId!.Value))
            return IdentityErrors.SectionNotFound;

        var learners = await _learners.ListBySectionAsync(section.Id, ct);
        IReadOnlyList<SectionLearnerResponse> roster = learners
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .Select(l => new SectionLearnerResponse(l.Id.Value, l.Name, l.Points))
            .ToList();
        return Result.Success(roster);
    }
}
