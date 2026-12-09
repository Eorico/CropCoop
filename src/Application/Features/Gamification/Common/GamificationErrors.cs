using Domain.Common;

namespace Application.Features.Gamification.Common;

public static class GamificationErrors
{
    public static Error RewardNotFound(string code) =>
        Error.NotFound("Reward.NotFound", $"There is no reward called '{code}'.");

    public static Error RewardLocked(string name, int level, int points) =>
        Error.Conflict("Reward.Locked", points > 0
            ? $"{name} unlocks at level {level} with {points} points."
            : $"{name} unlocks at level {level}.");

    public static Error LevelLocked(string what, int requiredLevel, int currentLevel) =>
        Error.Conflict("Progression.LevelLocked",
            $"{what} unlocks at level {requiredLevel}. You are level {currentLevel}.");
}
