using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using FluentValidation;
using MediatR;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record LogoutUserCommand(string RefreshToken) : IRequest<Result>, ITransactionalRequest;

public sealed class LogoutUserCommandValidator : AbstractValidator<LogoutUserCommand>
{
    public LogoutUserCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}

/// <summary>Идемпотентен: неизвестный или уже отозванный токен не считается ошибкой.</summary>
public sealed class LogoutUserCommandHandler : IRequestHandler<LogoutUserCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public LogoutUserCommandHandler(
        IRefreshTokenRepository refreshTokens,
        IRefreshTokenGenerator refreshTokenGenerator,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _refreshTokens = refreshTokens;
        _refreshTokenGenerator = refreshTokenGenerator;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result> Handle(LogoutUserCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var token = await _refreshTokens.FindByHashForUpdateAsync(
            _refreshTokenGenerator.Hash(request.RefreshToken.Trim()),
            cancellationToken);

        if (token is null)
        {
            return Result.Success();
        }

        await _refreshTokens.RevokeAsync(token.Id, TokenRevocationReasons.Logout, null, now, cancellationToken);
        await _auditWriter.WriteAsync(token.UserId, AuditEventType.LoggedOut, true, cancellationToken: cancellationToken);

        return Result.Success();
    }
}

public sealed record LogoutAllSessionsCommand : IRequest<Result>, ITransactionalRequest;

public sealed class LogoutAllSessionsCommandHandler : IRequestHandler<LogoutAllSessionsCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;
    private readonly ICurrentUser _currentUser;

    public LogoutAllSessionsCommandHandler(
        IRefreshTokenRepository refreshTokens,
        IAuditWriter auditWriter,
        IClock clock,
        ICurrentUser currentUser)
    {
        _refreshTokens = refreshTokens;
        _auditWriter = auditWriter;
        _clock = clock;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(LogoutAllSessionsCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        var now = _clock.UtcNow;
        var revoked = await _refreshTokens.RevokeAllForUserAsync(userId, TokenRevocationReasons.Logout, now, cancellationToken);
        await _auditWriter.WriteAsync(userId, AuditEventType.AllSessionsRevoked, true, new { revoked }, cancellationToken);

        return Result.Success();
    }
}
