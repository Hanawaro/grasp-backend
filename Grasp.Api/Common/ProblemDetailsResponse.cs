using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Grasp.Api.Common;

/// <summary>
/// RFC 7807: ручная сериализация нужна, чтобы Content-Type был именно
/// application/problem+json (WriteAsJsonAsync всегда ставит application/json).
/// </summary>
public static class ProblemDetailsResponse
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, ProblemDetails problem, CancellationToken cancellationToken)
    {
        if (context.Response.HasStarted)
        {
            return Task.CompletedTask;
        }

        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(problem, problem.GetType(), SerializerOptions),
            cancellationToken);
    }
}
