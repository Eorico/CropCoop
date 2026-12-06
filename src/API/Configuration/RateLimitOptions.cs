namespace API.Configuration;

// Rolling 5-minute limits per client IP (plan section 13).
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";
    public const string AuthPolicy = "auth";

    public int WindowSeconds { get; set; } = 300;         // 5-minute window
    public int AuthPermitLimit { get; set; } = 10;        // login/register/refresh per IP
    public int GlobalPermitLimit { get; set; } = 600;     // safety net per IP, every endpoint
}
