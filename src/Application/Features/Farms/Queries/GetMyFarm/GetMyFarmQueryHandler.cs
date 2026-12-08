using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Farms.Common;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Queries.GetMyFarm;

public sealed class GetMyFarmQueryHandler : IRequestHandler<GetMyFarmQuery, Result<FarmResponse>>
{
    private readonly IFarmRepository _farms;
    private readonly ICurrentUser _currentUser;

    public GetMyFarmQueryHandler(IFarmRepository farms, ICurrentUser currentUser)
    {
        _farms = farms;
        _currentUser = currentUser;
    }

    public async Task<Result<FarmResponse>> Handle(GetMyFarmQuery query, CancellationToken ct)
    {
        var farm = await _farms.GetByOwnerAsync(new LearnerId(_currentUser.UserId!.Value), ct);
        return farm is null ? FarmErrors.FarmNotFound : farm.ToResponse();
    }
}
