namespace Grasp.Domain.Modules.Auth.Tokens;

public sealed class RefreshToken
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    /** Одна сессия (устройство/браузер) — одна цепочка ротаций */
    public Guid SessionId { get; init; }
    public string TokenHash { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; init; }
    public Guid? ReplacedByTokenId { get; init; }
    public string? RevocationReason { get; init; }
    public string? IpAddress { get; init; }
    public string? UserAgent { get; init; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public bool IsReused => RevokedAt is not null;
}

public enum UserTokenPurpose
{
    EmailVerification = 0,
    PasswordReset = 1
}

public sealed class UserToken
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public UserTokenPurpose Purpose { get; init; }
    public string TokenHash { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? ConsumedAt { get; init; }
}
