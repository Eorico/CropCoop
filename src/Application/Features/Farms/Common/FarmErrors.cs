using Domain.Common;

namespace Application.Features.Farms.Common;

public static class FarmErrors
{
    public static readonly Error FarmNotFound =
        Error.NotFound("Farm.NotFound", "You don't have a farm yet. Create one first.");

    public static readonly Error FarmAlreadyExists =
        Error.Conflict("Farm.AlreadyExists", "You already have a farm.");

    public static readonly Error PlotNotFound =
        Error.NotFound("Farm.PlotNotFound", "That plot is not on your farm.");

    public static readonly Error PlotAlreadyUnlocked =
        Error.Conflict("Farm.PlotAlreadyUnlocked", "That plot is already unlocked.");

    public static Error NotEnoughPoints(int required, int current) =>
        new("Farm.NotEnoughPoints", $"This plot needs {required} points to unlock; you have {current}.");

    public static readonly Error LearnerNotFound =
        Error.NotFound("Farm.LearnerNotFound", "Your learner account no longer exists.");
}
