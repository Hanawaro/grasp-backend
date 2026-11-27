using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;

namespace Grasp.Application.Modules.Users.Commands;

public sealed record SetUserStatusCommand(Guid UserId, UserStatus Status) : IRequest<Result>, ITransactionalRequest;

public sealed class SetUserStatusCommandValidator : AbstractValidator<SetUserStatusCommand>
{
    public SetUserStatusCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class SetUserStatusCommandHandler : IRequestHandler<SetUserStatusCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAuditWriter _auditWriter;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public SetUserStatusCommandHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IAuditWriter auditWriter,
        ICurrentUser currentUser,
        IClock clock)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _auditWriter = auditWriter;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result> Handle(SetUserStatusCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId == request.UserId)
        {
            return Result.Failure(AuthErrors.CannotChangeOwnStatus);
        }

        var user = await _users.FindByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.UserNotFound);
        }

        var now = _clock.UtcNow;
        await _users.UpdateStatusAsync(user.Id, request.Status, Guid.NewGuid(), now, cancellationToken);

        if (request.Status != UserStatus.Active)
        {
            await _refreshTokens.RevokeAllForUserAsync(user.Id, TokenRevocationReasons.AccountSuspended, now, cancellationToken);
        }

        await _auditWriter.WriteAsync(
            user.Id,
            AuditEventType.UserStatusChanged,
            true,
            new { status = request.Status.ToString().ToLowerInvariant() },
            cancellationToken);

        return Result.Success();
    }
}

public sealed record RevokeUserSessionsCommand(Guid UserId) : IRequest<Result>, ITransactionalRequest;

public sealed class RevokeUserSessionsCommandValidator : AbstractValidator<RevokeUserSessionsCommand>
{
    public RevokeUserSessionsCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}

public sealed class RevokeUserSessionsCommandHandler : IRequestHandler<RevokeUserSessionsCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public RevokeUserSessionsCommandHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result> Handle(RevokeUserSessionsCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.UserNotFound);
        }

        var now = _clock.UtcNow;
        var revoked = await _refreshTokens.RevokeAllForUserAsync(user.Id, TokenRevocationReasons.AdminRevoked, now, cancellationToken);
        await _users.RotateSecurityStampAsync(user.Id, Guid.NewGuid(), now, cancellationToken);

        await _auditWriter.WriteAsync(user.Id, AuditEventType.AllSessionsRevoked, true, new { revoked, by = "admin" }, cancellationToken);

        return Result.Success();
    }
}
