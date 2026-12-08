using Domain.Farms.Entities;

namespace Application.Features.Farms.DTOs;

public static class FarmMapping
{
    public static FarmResponse ToResponse(this Farm farm) => new(
        farm.Id.Value,
        farm.Rows,
        farm.Columns,
        farm.CreatedAtUtc,
        farm.Plots
            .OrderBy(p => p.Row).ThenBy(p => p.Column)
            .Select(p => new PlotResponse(p.Id.Value, p.Row, p.Column, p.Status.ToString(),
                p.UnlockCost, p.UnlockedAtUtc, p.OccupantId))
            .ToList());
}
