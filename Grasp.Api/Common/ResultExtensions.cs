using Grasp.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Grasp.Api.Common;

public static class ResultExtensions
{
    public static IActionResult ToActionResult(this Result result, ControllerBase controller)
    {
        return result.IsFailure
            ? ToProblem(result.Error, controller)
            : new NoContentResult();
    }

    public static IActionResult ToActionResult<T>(this Result<T> result, ControllerBase controller)
    {
        return result.IsSuccess
            ? new OkObjectResult(result.Value)
            : ToProblem(result.Error, controller);
    }

    private static IActionResult ToProblem(Error error, ControllerBase controller)
    {
        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Locked => StatusCodes.Status423Locked,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status500InternalServerError
        };

        if (error.Type == ErrorType.Validation && error.ValidationErrors is { Count: > 0 } validationErrors)
        {
            var validationProblem = new ValidationProblemDetails(
                new Dictionary<string, string[]>(validationErrors, StringComparer.OrdinalIgnoreCase))
            {
                Status = statusCode,
                Title = "Ошибка валидации",
                Instance = controller.Request.Path,
                Type = $"https://httpstatuses.io/{statusCode}"
            };

            validationProblem.Extensions["code"] = error.Code;
            validationProblem.Extensions["traceId"] = controller.HttpContext.TraceIdentifier;

            return new ObjectResult(validationProblem) { StatusCode = statusCode };
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode >= 500 ? "Внутренняя ошибка" : "Запрос отклонён",
            Detail = error.Message,
            Instance = controller.Request.Path,
            Type = $"https://httpstatuses.io/{statusCode}"
        };

        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = controller.HttpContext.TraceIdentifier;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
