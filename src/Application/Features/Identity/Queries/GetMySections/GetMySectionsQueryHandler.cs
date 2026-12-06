using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Identity.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Identity.Queries.GetMySections;

public sealed class GetMySectionsQueryHandler
    : IRequestHandler<GetMySectionsQuery, IReadOnlyList<SectionResponse>>
{
    private readonly ISectionRepository _sections;
    private readonly ICurrentUser _currentUser;

    public GetMySectionsQueryHandler(ISectionRepository sections, ICurrentUser currentUser)
    {
        _sections = sections;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<SectionResponse>> Handle(GetMySectionsQuery query, CancellationToken ct)
    {
        var sections = await _sections.ListByTeacherAsync(new TeacherId(_currentUser.UserId!.Value), ct);
        return sections
            .Select(s => new SectionResponse(s.Id.Value, s.Name, s.JoinCode.Value, s.CreatedAtUtc))
            .ToList();
    }
}
