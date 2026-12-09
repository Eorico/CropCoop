using Application.Abstractions.Persistence.Repositories;
using Application.Abstractions.Security;
using Application.Features.Farms.Common;
using Application.Features.Farms.DTOs;
using Domain.Common;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;
using MediatR;

namespace Application.Features.Farms.Commands.UnlockPlot;

public sealed class UnlockPlotCommandHandler : IRequestHandler<UnlockPlotCommand, Result<FarmResponse>>
{
    private readonly IFarmRepository _farms;
    private readonly ILearnerRepository _learners;
    private readonly IPointsLedger _ledger;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _time;

    public UnlockPlotCommandHandler(IFarmRepository farms, ILearnerRepository learners, IPointsLedger ledger,
        ICurrentUser currentUser, TimeProvider time)
    {
        _ledger = ledger;
        _farms = farms;
        _learners = learners;
        _currentUser = currentUser;
        _time = time;
    }

    public async Task<Result<FarmResponse>> Handle(UnlockPlotCommand cmd, CancellationToken ct)
    {
        var learnerId = new LearnerId(_currentUser.UserId!.Value);

        var farm = await _farms.GetByOwnerAsync(learnerId, ct);
        if (farm is null) return FarmErrors.FarmNotFound;

        var plot = farm.FindPlot(new PlotId(cmd.PlotId));
        if (plot is null) return FarmErrors.PlotNotFound;
        if (plot.IsUnlocked) return FarmErrors.PlotAlreadyUnlocked;

        // Points come from the ledger (the server's record), never from the request.
        if (await _learners.GetByIdAsync(learnerId, ct) is null) return FarmErrors.LearnerNotFound;
        var points = await _ledger.SettleAsync(learnerId, ct);
        if (points < plot.UnlockCost) return FarmErrors.NotEnoughPoints(plot.UnlockCost, points);

        farm.UnlockPlot(plot.Id, points, _time.GetUtcNow().UtcDateTime);
        await _farms.UpdateAsync(farm, ct);   // optimistic concurrency: a parallel unlock gets 409

        return farm.ToResponse();
    }
}
