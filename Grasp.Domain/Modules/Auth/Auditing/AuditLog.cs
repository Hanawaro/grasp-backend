namespace Grasp.Domain.Modules.Auth.Auditing;

public enum AuditEventType
{
    UserRegistered = 0,
    EmailConfirmationSent = 1,
    EmailConfirmed = 2,
    LoginSucceeded = 3,
    LoginFailed = 4,
    LoginLockedOut = 5,
    TokenRefreshed = 6,
    RefreshTokenReuseDetected = 7,
    LoggedOut = 8,
    AllSessionsRevoked = 9,
    PasswordChanged = 10,
    PasswordResetRequested = 11,
    PasswordResetCompleted = 12,
    RoleAssigned = 13,
    UserStatusChanged = 14,
    SessionRevoked = 15
}

public sealed class AuditLog
{
    public long Id { get; init; }
    public Guid? UserId { get; init; }
    public AuditEventType EventType { get; init; }
    public bool Succeeded { get; init; }
    public string? IpAddress { get; init; }
    public string? UserAgent { get; init; }
    public string? Metadata { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
