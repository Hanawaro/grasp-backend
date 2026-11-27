using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Grasp.Api.OpenApi;

/// <summary>
/// Реалистичные примеры запросов в Swagger UI. Примеры не содержат секретов
/// и не подставляются как значения по умолчанию.
/// </summary>
public sealed class AuthExamplesOperationFilter : IOperationFilter
{
    private static readonly Dictionary<string, string> Examples = new(StringComparer.OrdinalIgnoreCase)
    {
        ["api/v1/auth/register"] = """
            {"email":"user@example.com","password":"StrongPass123"}
            """,
        ["api/v1/auth/login"] = """
            {"email":"user@example.com","password":"StrongPass123"}
            """,
        ["api/v1/auth/refresh"] = """
            {"refreshToken":"8fJ2c9xQ4m0s7Kk1V6yT3pR5nB8lZ0aW2eD4hG7jM1o"}
            """,
        ["api/v1/auth/confirm-email"] = """
            {"email":"user@example.com","token":"confirmation-token-from-email"}
            """,
        ["api/v1/auth/resend-confirmation"] = """
            {"email":"user@example.com"}
            """,
        ["api/v1/auth/forgot-password"] = """
            {"email":"user@example.com"}
            """,
        ["api/v1/auth/reset-password"] = """
            {"email":"user@example.com","token":"reset-token-from-email","newPassword":"NewStrongPass456"}
            """,
        ["api/v1/auth/change-password"] = """
            {"currentPassword":"StrongPass123","newPassword":"NewStrongPass456"}
            """,
        ["api/v1/auth/logout"] = """
            {"refreshToken":"8fJ2c9xQ4m0s7Kk1V6yT3pR5nB8lZ0aW2eD4hG7jM1o"}
            """,
        ["api/v1/users/{id}/roles"] = """
            {"roleName":"admin"}
            """,
        ["api/v1/users/{id}/status"] = """
            {"status":"suspended"}
            """
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath?.Trim('/');
        if (path is null || operation.RequestBody is null || !Examples.TryGetValue(path, out var json))
        {
            return;
        }

        var mediaType = operation.RequestBody.Content.Values.FirstOrDefault();
        if (mediaType is not null)
        {
            mediaType.Example = OpenApiAnyFactory.CreateFromJson(json);
        }
    }
}
