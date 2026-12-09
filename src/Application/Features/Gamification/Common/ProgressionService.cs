using Application.Abstractions.Catalog;
using Application.Abstractions.Persistence.Repositories;
using Domain.Common;
using Domain.Gamification.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Application.Features.Gamification.Common;

// A learner's level, always computed from the ledger (settled first), so it can't drift from points.
public sealed class ProgressionService
{
    private readonly IPointsLedger _ledger;
    private readonly IProgressionCatalog _catalog;

    public ProgressionService(IPointsLedger ledger, IProgressionCatalog catalog)
    {
        _ledger = ledger;
        _catalog = catalog;
    }

    public async Task<LevelStanding> StandingAsync(LearnerId learnerId, CancellationToken ct) =>
        _catalog.Levels.StandingFor(await _ledger.SettleAsync(learnerId, ct));

    // Content (an activity, a crop) gated behind a level.
    public async Task<Result<LevelStanding>> RequireLevelAsync(LearnerId learnerId, int requiredLevel, string what,
        CancellationToken ct)
    {
        var standing = await StandingAsync(learnerId, ct);
        return standing.Level.Number >= requiredLevel
            ? standing
            : GamificationErrors.LevelLocked(what, requiredLevel, standing.Level.Number);
    }
}
