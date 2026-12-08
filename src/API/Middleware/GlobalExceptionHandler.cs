using Application.Abstractions.Persistence;
using Application.Behaviors.Authorization;
using Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace API.Middleware;

// Catches every unhandled exception, maps it to ProblemDetails, logs it, and echoes the
// correlation id so a client-visible failure ties back to the exact server log line.
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext ctx, Exception ex, CancellationToken ct)
    {
        var correlationId = ctx.TraceIdentifier;   // set by CorrelationIdMiddleware

        var (status, title) = ex switch
        {
            ValidationException          => (StatusCodes.Status400BadRequest, "Validation failed"),
            DomainException              => (StatusCodes.Status400BadRequest, ex.Message),
            UnauthorizedAccessException  => (StatusCodes.Status401Unauthorized, "Authentication is required"),
            ForbiddenAccessException     => (StatusCodes.Status403Forbidden, "Access denied"),
            UniqueConstraintViolationException => (StatusCodes.Status409Conflict, ex.Message),
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, ex.Message),
            _                            => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        // 5xx is unexpected (log as error); 4xx is a client/domain issue (log as warning).
        if (status >= 500)
            _logger.LogError(ex, "Unhandled exception. CorrelationId={CorrelationId}", correlationId);
        else
            _logger.LogWarning("Request failed with {Status}: {Message}. CorrelationId={CorrelationId}",
                status, ex.Message, correlationId);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Extensions = { ["correlationId"] = correlationId }
        };

        if (ex is ValidationException ve)
            problem.Extensions["errors"] = ve.Errors.Select(e => e.ErrorMessage);

        ctx.Response.StatusCode = status;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
