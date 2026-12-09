using Domain.Common;

namespace Application.Features.Missions.Common;

public static class MissionErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Mission.NotFound", "That mission does not exist or is not assigned to you.");

    public static readonly Error Closed =
        Error.Conflict("Mission.Closed", "This mission is closed or past its due date.");

    public static readonly Error AlreadyClosed =
        Error.Conflict("Mission.AlreadyClosed", "This mission is already closed.");

    public static Error NotComplete(int done, int total) =>
        Error.Conflict("Mission.NotComplete", $"You have finished {done} of {total} goals. Finish them all to complete the mission.");

    public static Error InvalidGoal(string message) => new("Mission.InvalidGoal", message, ErrorType.Validation);
}

public static class MissionPoints
{
    public static string ForCompletion(Guid missionId, Guid learnerId) => $"mission:{missionId}:{learnerId}";
}
