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
        Guid sessionId,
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

/// <summary>
/// Проверка, что сессия (sid из access-токена) ещё не отозвана.
/// Без неё выход на другом устройстве не действовал бы до истечения токена.
/// </summary>
public interface ISessionValidator
{
    Task<bool> IsActiveAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken);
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
    public const string SessionRevoked = "session_revoked";
    public const string AccountSuspended = "account_suspended";
}
