using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;

namespace Grasp.Infrastructure.Modules.Auth.Security;

internal sealed class SessionValidator : ISessionValidator
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IClock _clock;

    public SessionValidator(IRefreshTokenRepository refreshTokens, IClock clock)
    {
        _refreshTokens = refreshTokens;
        _clock = clock;
    }

    public Task<bool> IsActiveAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        return _refreshTokens.IsSessionActiveAsync(userId, sessionId, _clock.UtcNow, cancellationToken);
    }
}
