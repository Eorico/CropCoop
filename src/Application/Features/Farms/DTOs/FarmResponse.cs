namespace Application.Features.Farms.DTOs;

// Status is "Locked", "Empty" or "Occupied". UnlockCost is the points a locked plot needs.
public sealed record PlotResponse(
    Guid Id,
    int Row,
    int Column,
    string Status,
    int UnlockCost,
    DateTime? UnlockedAtUtc,
    Guid? OccupantId);

public sealed record FarmResponse(
    Guid Id,
    int Rows,
    int Columns,
    DateTime CreatedAtUtc,
    IReadOnlyList<PlotResponse> Plots);
