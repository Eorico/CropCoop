using Domain.Common;

namespace Application.Features.Learning.Common;

public static class LearningErrors
{
    public static Error ActivityNotFound(string code) =>
        Error.NotFound("Learning.ActivityNotFound", $"There is no activity called '{code}'.");

    public static readonly Error AttemptNotFound =
        Error.NotFound("Learning.AttemptNotFound", "That attempt is not yours or does not exist.");

    public static readonly Error DecisionNotFound =
        Error.NotFound("Learning.DecisionNotFound", "That decision point is not part of this activity.");

    public static Error AttemptInProgress(string mode) => Error.Conflict("Learning.AttemptInProgress",
        $"You have an unfinished {mode.ToLowerInvariant()} attempt at this activity. Finish it first.");

    public static readonly Error InvalidChoice =
        new("Learning.InvalidChoice", "Pick only from the options given for this decision.", ErrorType.Validation);
}
