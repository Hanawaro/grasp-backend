using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth;

public sealed record AuthSession(AuthResponse Response, RefreshToken RefreshToken);

public interface IAuthSessionFactory
{
    /// <summary>Без sessionId создаётся новая сессия (вход), с ним — ротация в рамках неё.</summary>
    Task<AuthSession> CreateAsync(User user, Guid? sessionId, CancellationToken cancellationToken);
}

/// <summary>
/// Единая точка выпуска пары access/refresh. Убирает дублирование между login и refresh.
/// </summary>
internal sealed class AuthSessionFactory : IAuthSessionFactory
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAccessTokenGenerator _accessTokenGenerator;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IClientContext _clientContext;
    private readonly IClock _clock;
    private readonly IOptions<JwtOptions> _jwtOptions;

    public AuthSessionFactory(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IAccessTokenGenerator accessTokenGenerator,
        IRefreshTokenGenerator refreshTokenGenerator,
        IClientContext clientContext,
        IClock clock,
        IOptions<JwtOptions> jwtOptions)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _accessTokenGenerator = accessTokenGenerator;
        _refreshTokenGenerator = refreshTokenGenerator;
        _clientContext = clientContext;
        _clock = clock;
        _jwtOptions = jwtOptions;
    }

    public async Task<AuthSession> CreateAsync(User user, Guid? sessionId, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var roles = await _users.GetRolesAsync(user.Id, cancellationToken);
        var permissions = await _users.GetPermissionsAsync(user.Id, cancellationToken);

        var session = sessionId ?? Guid.NewGuid();
        var accessToken = _accessTokenGenerator.Create(user, roles, permissions, session, now);
        var generated = _refreshTokenGenerator.Generate();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SessionId = session,
            TokenHash = generated.Hash,
            CreatedAt = now,
            ExpiresAt = now.Add(_jwtOptions.Value.RefreshTokenLifetime),
            IpAddress = _clientContext.IpAddress,
            UserAgent = Truncate(_clientContext.UserAgent, 512)
        };

        await _refreshTokens.InsertAsync(refreshToken, cancellationToken);

        var response = new AuthResponse
        {
            AccessToken = accessToken.Value,
            AccessTokenExpiresAt = accessToken.ExpiresAt,
            ExpiresInSeconds = Math.Max(1, (int)(accessToken.ExpiresAt - now).TotalSeconds),
            RefreshToken = generated.Token,
            RefreshTokenExpiresAt = refreshToken.ExpiresAt
        };

        return new AuthSession(response, refreshToken);
    }

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
