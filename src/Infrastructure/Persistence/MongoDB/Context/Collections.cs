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
}
