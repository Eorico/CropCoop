using Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace API.Extensions;

// Turns a failed use-case Result into a ProblemDetails response with the right status,
// the error code and the request's correlation id.
public static class ResultExtensions
{
    public static IActionResult Problem(this ControllerBase controller, Error error)
    {
        var status = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = error.Message,
            Extensions =
            {
                ["code"] = error.Code,
                ["correlationId"] = controller.HttpContext.TraceIdentifier
            }
        };
        return new ObjectResult(problem) { StatusCode = status };
    }

    public static IActionResult OkOrProblem<T>(this ControllerBase controller, Result<T> result) =>
        result.IsSuccess ? controller.Ok(result.Value) : controller.Problem(result.Error);
}
