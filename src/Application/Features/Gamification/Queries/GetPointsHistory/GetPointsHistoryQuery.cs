using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Behaviors.Authorization;
using Application.Features.Gamification.DTOs;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Gamification.Queries.GetPointsHistory;

// The caller's ledger, newest first: every point they earned and why.
public sealed record GetPointsHistoryQuery(int Page = 1, int PageSize = 20) : IRequest<PointsHistoryResponse>, IAuthorizedRequest
{
    public IReadOnlyCollection<string> RequiredRoles => new[] { nameof(Role.Learner) };
}

public sealed class GetPointsHistoryQueryHandler : IRequestHandler<GetPointsHistoryQuery, PointsHistoryResponse>
{
    private readonly IPointsLedger _ledger;
    private readonly ICurrentUser _currentUser;

    public GetPointsHistoryQueryHandler(IPointsLedger ledger, ICurrentUser currentUser)
    {
        _ledger = ledger;
        _currentUser = currentUser;
    }

    public async Task<PointsHistoryResponse> Handle(GetPointsHistoryQuery query, CancellationToken ct) =>
        (await _ledger.HistoryAsync(new LearnerId(_currentUser.UserId!.Value), query.Page, query.PageSize, ct)).ToResponse();
}
