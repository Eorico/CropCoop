namespace Infrastructure.Persistence.MongoDB.Context;

// Collection names, defined once (plan section 12).
public static class Collections
{
    public const string Learners = "learners";
    public const string Teachers = "teachers";
    public const string Sections = "sections";
    public const string RefreshTokens = "refresh_tokens";
    public const string Farms = "farms";
    public const string Crops = "crops";
    public const string Attempts = "attempt_sessions";
    public const string PointsLedger = "points_ledger";
    public const string Inventories = "inventories";
    public const string LearnerRewards = "learner_rewards";
    public const string Coops = "coops";
    public const string Chickens = "chickens";
    public const string Missions = "missions";
    public const string MissionCompletions = "learner_missions";
    public const string LearnerBadges = "learner_badges";
    public const string LearnerProgress = "learner_progress";
}
