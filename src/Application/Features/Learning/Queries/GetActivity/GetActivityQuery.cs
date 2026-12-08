using Application.Abstractions.Catalog;
using Application.Features.Learning.Common;
using Application.Features.Learning.DTOs;
using Domain.Common;
using MediatR;

namespace Application.Features.Learning.Queries.GetActivity;

// One activity with its decision points, without answers or feedback.
public sealed record GetActivityQuery(string Code) : IRequest<Result<ActivityResponse>>;

public sealed class GetActivityQueryHandler : IRequestHandler<GetActivityQuery, Result<ActivityResponse>>
{
    private readonly IActivityCatalog _catalog;
    public GetActivityQueryHandler(IActivityCatalog catalog) => _catalog = catalog;

    public Task<Result<ActivityResponse>> Handle(GetActivityQuery query, CancellationToken ct) =>
        Task.FromResult(_catalog.Find(query.Code) is { } activity
            ? (Result<ActivityResponse>)activity.ToResponse()
            : LearningErrors.ActivityNotFound(query.Code));
}
