using System.Globalization;
using System.Threading.RateLimiting;
using API.Configuration;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Extensions;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<RateLimitOptions>()
            .Bind(config.GetSection(RateLimitOptions.SectionName))
            .Validate(o => o.WindowSeconds > 0, "RateLimit:WindowSeconds must be greater than 0.")
            .Validate(o => o.AuthPermitLimit > 0, "RateLimit:AuthPermitLimit must be greater than 0.")
            .Validate(o => o.GlobalPermitLimit > 0, "RateLimit:GlobalPermitLimit must be greater than 0.")
            .ValidateOnStart();

        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitOptions>>((limiter, options) =>
            {
                var o = options.Value;
                var window = TimeSpan.FromSeconds(o.WindowSeconds);

                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                limiter.OnRejected = (context, _) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                    return ValueTask.CompletedTask;
                };

                // Safety net on every endpoint, per client IP.
                limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                    RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx), _ => Window(o.GlobalPermitLimit, window)));

                // Tight limit on credential endpoints, per client IP.
                limiter.AddPolicy(RateLimitOptions.AuthPolicy, ctx =>
                    RateLimitPartition.GetFixedWindowLimiter(ClientIp(ctx), _ => Window(o.AuthPermitLimit, window)));
            });

        return services;
    }

    private static string ClientIp(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static FixedWindowRateLimiterOptions Window(int permits, TimeSpan window) => new()
    {
        PermitLimit = permits,
        Window = window,
        QueueLimit = 0,
        AutoReplenishment = true
    };
}
