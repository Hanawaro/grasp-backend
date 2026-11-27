using Grasp.Application.Common.Abstractions;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;

namespace Grasp.UnitTests.TestSupport;

internal sealed class TestClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan delta) => UtcNow = UtcNow.Add(delta);
}

internal static class TestUsers
{
    public static User Create(
        string email = "user@example.com",
        bool confirmed = true,
        UserStatus status = UserStatus.Active,
        DateTimeOffset? lockoutEnd = null,
        DateTimeOffset? now = null)
    {
        var current = now ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        return new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = EmailNormalizer.Normalize(email),
            PasswordHash = "hashed-password",
            Status = status,
            EmailConfirmedAt = confirmed ? current : null,
            FailedLoginAttempts = 0,
            LockoutEnd = lockoutEnd,
            SecurityStamp = Guid.NewGuid(),
            PasswordChangedAt = current,
            CreatedAt = current,
            UpdatedAt = current
        };
    }
}

internal sealed class TestClientContext : IClientContext
{
    public string? IpAddress { get; init; } = "127.0.0.1";

    public string? UserAgent { get; init; } = "unit-tests";
}

internal static class TokenFactory
{
    public static RefreshToken Refresh(Guid userId, DateTimeOffset now, DateTimeOffset? revokedAt = null, DateTimeOffset? expiresAt = null)
        => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = "hash",
            CreatedAt = now,
            ExpiresAt = expiresAt ?? now.AddDays(30),
            RevokedAt = revokedAt
        };

    public static Grasp.Application.Modules.Auth.Dtos.AuthResponse Response(string access = "access-token", string refresh = "refresh-token")
        => new()
        {
            AccessToken = access,
            RefreshToken = refresh,
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
            RefreshTokenExpiresAt = DateTimeOffset.UtcNow.AddDays(30),
            ExpiresInSeconds = 900
        };
}
