using Grasp.Domain.Modules.Auth.Users;

namespace Grasp.Application.Modules.Auth.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);

    /// <summary>
    /// Хэш-пустышка для выравнивания времени ответа, когда пользователь не найден.
    /// Проверка пароля против него выполняется впустую, но стоит столько же, сколько реальная.
    /// </summary>
    string DummyHash { get; }
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface IAccessTokenGenerator
{
    AccessToken Create(
        User user,
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permissions,
        DateTimeOffset now);
}

public sealed record GeneratedRefreshToken(string Token, string Hash);

public interface IRefreshTokenGenerator
{
    GeneratedRefreshToken Generate();

    string Hash(string token);
}

/// <summary>
/// Проверка актуальности access-токена: пользователь активен и security stamp
/// не менялся (смена пароля, роли, блокировка инвалидируют выданные токены).
/// </summary>
public interface ISecurityStampValidator
{
    Task<bool> IsValidAsync(Guid userId, Guid securityStamp, CancellationToken cancellationToken);
}

public interface IEmailSender
{
    Task SendEmailConfirmationAsync(string email, string token, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(string email, string token, CancellationToken cancellationToken);
}

public static class TokenRevocationReasons
{
    public const string Logout = "logout";
    public const string Rotated = "rotated";
    public const string ReuseDetected = "reuse_detected";
    public const string PasswordChanged = "password_changed";
    public const string AdminRevoked = "admin_revoked";
    public const string AccountSuspended = "account_suspended";
}
