using FluentValidation;
using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Common.Abstractions.Realtime;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using MediatR;

namespace Grasp.Application.Modules.Auth.Commands;

/// <summary>Закрывает одну сессию; текущую тоже можно — клиент затем выйдет локально.</summary>
public sealed record RevokeSessionCommand(Guid SessionId) : IRequest<Result>, ITransactionalRequest;

public sealed class RevokeSessionCommandValidator : AbstractValidator<RevokeSessionCommand>
{
    public RevokeSessionCommandValidator()
    {
        RuleFor(x => x.SessionId).NotEmpty();
    }
}

public sealed class RevokeSessionCommandHandler : IRequestHandler<RevokeSessionCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAuditWriter _auditWriter;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly ISessionsNotifier _sessionsNotifier;

    public RevokeSessionCommandHandler(
        IRefreshTokenRepository refreshTokens,
        IAuditWriter auditWriter,
        ICurrentUser currentUser,
        IClock clock,
        ISessionsNotifier sessionsNotifier)
    {
        _refreshTokens = refreshTokens;
        _auditWriter = auditWriter;
        _currentUser = currentUser;
        _clock = clock;
        _sessionsNotifier = sessionsNotifier;
    }

    public async Task<Result> Handle(RevokeSessionCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        var revoked = await _refreshTokens.RevokeSessionAsync(
            userId,
            request.SessionId,
            TokenRevocationReasons.SessionRevoked,
            _clock.UtcNow,
            cancellationToken);

        if (!revoked)
        {
            return Result.Failure(Error.NotFound("auth.session_not_found", "Сессия не найдена или уже закрыта."));
        }

        await _auditWriter.WriteAsync(
            userId,
            AuditEventType.SessionRevoked,
            true,
            new { sessionId = request.SessionId, current = request.SessionId == _currentUser.SessionId },
            cancellationToken);

        await _sessionsNotifier.SessionsChangedAsync(userId, cancellationToken);

        return Result.Success();
    }
}

/// <summary>Закрывает все сессии пользователя, кроме текущей.</summary>
public sealed record RevokeOtherSessionsCommand : IRequest<Result>, ITransactionalRequest;

public sealed class RevokeOtherSessionsCommandHandler : IRequestHandler<RevokeOtherSessionsCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAuditWriter _auditWriter;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly ISessionsNotifier _sessionsNotifier;

    public RevokeOtherSessionsCommandHandler(
        IRefreshTokenRepository refreshTokens,
        IAuditWriter auditWriter,
        ICurrentUser currentUser,
        IClock clock,
        ISessionsNotifier sessionsNotifier)
    {
        _refreshTokens = refreshTokens;
        _auditWriter = auditWriter;
        _currentUser = currentUser;
        _clock = clock;
        _sessionsNotifier = sessionsNotifier;
    }

    public async Task<Result> Handle(RevokeOtherSessionsCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId || _currentUser.SessionId is not { } sessionId)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        var revoked = await _refreshTokens.RevokeAllExceptAsync(
            userId,
            sessionId,
            TokenRevocationReasons.SessionRevoked,
            _clock.UtcNow,
            cancellationToken);

        await _auditWriter.WriteAsync(
            userId,
            AuditEventType.AllSessionsRevoked,
            true,
            new { revoked, keepCurrent = true },
            cancellationToken);

        await _sessionsNotifier.SessionsChangedAsync(userId, cancellationToken);

        return Result.Success();
    }
}
