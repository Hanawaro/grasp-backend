namespace Grasp.Domain.Modules.Auth.Users;

public sealed class User
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string NormalizedEmail { get; init; } = string.Empty;
    public string PasswordHash { get; init; } = string.Empty;
    public UserStatus Status { get; init; } = UserStatus.Active;
    public DateTimeOffset? EmailConfirmedAt { get; init; }
    public int FailedLoginAttempts { get; init; }
    public DateTimeOffset? LockoutEnd { get; init; }
    public DateTimeOffset? LastLoginAt { get; init; }
    public Guid SecurityStamp { get; init; }
    public DateTimeOffset PasswordChangedAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public bool IsEmailConfirmed => EmailConfirmedAt.HasValue;

    public bool IsActive => Status == UserStatus.Active;

    public bool IsLockedOut(DateTimeOffset now) => LockoutEnd is { } end && end > now;

    public static User Create(
        string email,
        string passwordHash,
        DateTimeOffset now,
        Guid? id = null)
    {
        return new User
        {
            Id = id ?? Guid.NewGuid(),
            Email = EmailNormalizer.Trim(email),
            NormalizedEmail = EmailNormalizer.Normalize(email),
            PasswordHash = passwordHash,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid(),
            PasswordChangedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        };
    }
}
