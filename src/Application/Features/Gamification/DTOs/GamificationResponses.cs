using Application.Abstractions.Persistence.Repositories;
using Application.Features.Inventory.DTOs;
using Domain.Gamification.ValueObjects;

namespace Application.Features.Gamification.DTOs;

public sealed record LevelResponse(int Number, string Title, int MinPoints);

public sealed record LevelStandingResponse(int Level, string Title, int? NextLevel, int? NextLevelAt, int PointsToNext,
    int ProgressPercent);

public sealed record PointsSummaryResponse(int Points, LevelStandingResponse Standing);

public sealed record PointsEntryResponse(int Amount, string Reason, DateTime AtUtc);

public sealed record PointsHistoryResponse(IReadOnlyList<PointsEntryResponse> Entries, int Page, int PageSize, long TotalEntries);

public sealed record RewardItemResponse(string ItemCode, int Quantity);

// Status: Locked (not reached yet), Available (can claim now) or Claimed.
public sealed record RewardResponse(string Code, string Name, string Description, string Kind, int RequiredLevel,
    int RequiredPoints, IReadOnlyList<RewardItemResponse> Items, string Status, DateTime? ClaimedAtUtc);

public sealed record ClaimRewardResponse(RewardResponse Reward, IReadOnlyList<ItemChangeResponse> Items, bool IsReplay);

public static class GamificationMapping
{
    public static LevelResponse ToResponse(this LevelDefinition l) => new(l.Number, l.Title, l.MinPoints);

    public static LevelStandingResponse ToResponse(this LevelStanding s) => new(
        s.Level.Number, s.Level.Title, s.Next?.Number, s.Next?.MinPoints, s.PointsToNext, s.ProgressPercent);

    public static PointsHistoryResponse ToResponse(this PointsHistoryPage p) => new(
        p.Entries.Select(e => new PointsEntryResponse(e.Amount, e.Reason, e.AtUtc)).ToList(), p.Page, p.PageSize, p.TotalEntries);

    public static RewardResponse ToResponse(this RewardDefinition r, LevelStanding standing, DateTime? claimedAtUtc) => new(
        r.Code, r.Name, r.Description, r.Kind.ToString(), r.RequiredLevel, r.RequiredPoints,
        r.Items.Select(i => new RewardItemResponse(i.ItemCode, i.Quantity)).ToList(),
        claimedAtUtc is not null ? "Claimed" : r.IsUnlockedFor(standing) ? "Available" : "Locked",
        claimedAtUtc);
}
