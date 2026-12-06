namespace API.Middleware;

// Gives every request a unique id, echoed in the X-Correlation-ID response header
// and attached to every log line written during the request.
public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        var id = context.Request.Headers[HeaderName].FirstOrDefault()
                 ?? Guid.NewGuid().ToString("N");

        // TraceIdentifier survives the exception handler clearing the response,
        // so GlobalExceptionHandler can always report the same id.
        context.TraceIdentifier = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope("CorrelationId:{CorrelationId}", id))
            await _next(context);
    }
}
