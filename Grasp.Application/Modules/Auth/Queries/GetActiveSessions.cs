using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Application.Modules.Auth.Security;
using MediatR;

namespace Grasp.Application.Modules.Auth.Queries;

public sealed record GetActiveSessionsQuery : IRequest<Result<IReadOnlyList<SessionDto>>>;

public sealed class GetActiveSessionsQueryHandler
    : IRequestHandler<GetActiveSessionsQuery, Result<IReadOnlyList<SessionDto>>>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public GetActiveSessionsQueryHandler(
        IRefreshTokenRepository refreshTokens,
        ICurrentUser currentUser,
        IClock clock)
    {
        _refreshTokens = refreshTokens;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<IReadOnlyList<SessionDto>>> Handle(
        GetActiveSessionsQuery request,
        CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result<IReadOnlyList<SessionDto>>.Failure(AuthErrors.NotAuthenticated);
        }

        var sessions = await _refreshTokens.GetActiveSessionsAsync(userId, _clock.UtcNow, cancellationToken);

        var dto = sessions
            .Select(session => new SessionDto(
                session.SessionId,
                session.CreatedAt,
                session.LastActiveAt,
                session.ExpiresAt,
                session.IpAddress,
                session.UserAgent,
                session.SessionId == _currentUser.SessionId))
            .ToList();

        return Result<IReadOnlyList<SessionDto>>.Success(dto);
    }
}
