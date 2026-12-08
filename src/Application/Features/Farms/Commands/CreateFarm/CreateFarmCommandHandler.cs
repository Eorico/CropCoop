using Application.Abstractions.Persistence;
using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Farms.Common;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Farms.Entities;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Commands.CreateFarm;

public sealed class CreateFarmCommandHandler : IRequestHandler<CreateFarmCommand, Result<FarmResponse>>
{
    private readonly IFarmRepository _farms;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public CreateFarmCommandHandler(IFarmRepository farms, ICurrentUser currentUser, TimeProvider time)
    {
        _farms = farms;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<FarmResponse>> Handle(CreateFarmCommand cmd, CancellationToken ct)
    {
        var ownerId = new LearnerId(_currentUser.UserId!.Value);

        if (await _farms.GetByOwnerAsync(ownerId, ct) is not null)
            return FarmErrors.FarmAlreadyExists;

        var farm = Farm.Create(ownerId, FarmLayout.Starter, _time.GetUtcNow().UtcDateTime);
        try
        {
            await _farms.AddAsync(farm, ct);
        }
        catch (UniqueConstraintViolationException)
        {
            return FarmErrors.FarmAlreadyExists;   // a simultaneous request created it first
        }

        return farm.ToResponse();
    }
}
