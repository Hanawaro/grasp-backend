namespace Grasp.Application.Modules.Auth.Dtos;

public sealed class AuthResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public DateTimeOffset AccessTokenExpiresAt { get; init; }
    public int ExpiresInSeconds { get; init; }
    public string RefreshToken { get; init; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; init; }
}

public sealed record RegisterUserResponse(Guid UserId, bool EmailConfirmationRequired);

/// <summary>Открытая сессия пользователя (одно устройство/браузер).</summary>
public sealed record SessionDto(
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActiveAt,
    DateTimeOffset ExpiresAt,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);
