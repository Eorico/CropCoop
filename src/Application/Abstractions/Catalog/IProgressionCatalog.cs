using Domain.Gamification.Rules;
using Domain.Gamification.ValueObjects;

namespace Application.Abstractions.Catalog;

// Level thresholds and the rewards they unlock.
public interface IProgressionCatalog
{
    LevelTable Levels { get; }
    IReadOnlyList<RewardDefinition> Rewards { get; }
    RewardDefinition? FindReward(string code);
}
