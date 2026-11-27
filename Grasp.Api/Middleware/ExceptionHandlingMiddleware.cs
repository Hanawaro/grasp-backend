using Grasp.Application.Common.Exceptions;
using Grasp.Api.Common;
using Microsoft.AspNetCore.Mvc;

namespace Grasp.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (RequestValidationException exception)
        {
            _logger.LogWarning(
                "Validation failed for {Method} {Path}: {@ValidationErrors}",
                context.Request.Method,
                context.Request.Path,
                exception.Errors);

            await WriteValidationProblemAsync(context, exception);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request {Method} {Path} was cancelled by the client", context.Request.Method, context.Request.Path);
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 499;
            }
        }
        catch (BadHttpRequestException)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status400BadRequest,
                "request.malformed",
                "Некорректный формат запроса.");
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path}. TraceId: {TraceId}",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier);

            await WriteProblemAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "server.error",
                "Внутренняя ошибка сервера. Обратитесь в поддержку и укажите traceId.");
        }
    }

    private static async Task WriteValidationProblemAsync(HttpContext context, RequestValidationException exception)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var problem = new ValidationProblemDetails(
            new Dictionary<string, string[]>(exception.Errors, StringComparer.OrdinalIgnoreCase))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Ошибка валидации",
            Instance = context.Request.Path,
            Type = "https://httpstatuses.io/400"
        };

        problem.Extensions["code"] = "validation.failed";
        problem.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.Clear();
        await ProblemDetailsResponse.WriteAsync(context, problem, context.RequestAborted);
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string code, string detail)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode >= 500 ? "Внутренняя ошибка" : "Запрос отклонён",
            Detail = detail,
            Instance = context.Request.Path,
            Type = $"https://httpstatuses.io/{statusCode}"
        };

        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.Clear();
        await ProblemDetailsResponse.WriteAsync(context, problem, context.RequestAborted);
    }
}
