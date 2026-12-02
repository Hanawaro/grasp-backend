using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Common.Abstractions.Realtime;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record LoginUserCommand(string Email, string Password) : IRequest<Result<AuthResponse>>, ITransactionalRequest;

public sealed class LoginUserCommandValidator : AbstractValidator<LoginUserCommand>
{
    public LoginUserCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class LoginUserCommandHandler : IRequestHandler<LoginUserCommand, Result<AuthResponse>>
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionFactory _sessionFactory;
    private readonly IAuditWriter _auditWriter;
    private readonly ISessionsNotifier _sessionsNotifier;
    private readonly IClock _clock;
    private readonly IOptions<AuthSecurityOptions> _securityOptions;

    public LoginUserCommandHandler(
        IUserRepository users,
        IPasswordHasher passwordHasher,
        IAuthSessionFactory sessionFactory,
        IAuditWriter auditWriter,
        ISessionsNotifier sessionsNotifier,
        IClock clock,
        IOptions<AuthSecurityOptions> securityOptions)
    {
        _users = users;
        _passwordHasher = passwordHasher;
        _sessionFactory = sessionFactory;
        _auditWriter = auditWriter;
        _sessionsNotifier = sessionsNotifier;
        _clock = clock;
        _securityOptions = securityOptions;
    }

    public async Task<Result<AuthResponse>> Handle(LoginUserCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var user = await _users.FindByNormalizedEmailAsync(EmailNormalizer.Normalize(request.Email), cancellationToken);

        if (user is null)
        {
            // Выравниваем время ответа: без пользователя всё равно считаем BCrypt.
            _passwordHasher.Verify(request.Password, _passwordHasher.DummyHash);
            await _auditWriter.WriteAsync(null, AuditEventType.LoginFailed, false, new { reason = "unknown_email" }, cancellationToken);
            return Result<AuthResponse>.Failure(AuthErrors.InvalidCredentials);
        }

        if (!user.IsActive)
        {
            await _auditWriter.WriteAsync(user.Id, AuditEventType.LoginFailed, false, new { reason = "suspended" }, cancellationToken);
            return Result<AuthResponse>.Failure(AuthErrors.AccountSuspended);
        }

        if (user.IsLockedOut(now))
        {
            await _auditWriter.WriteAsync(user.Id, AuditEventType.LoginLockedOut, false, new { reason = "lockout_active" }, cancellationToken);
            return Result<AuthResponse>.Failure(AuthErrors.AccountLocked);
        }

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            var state = await _users.RegisterFailedLoginAsync(
                user.Id,
                _securityOptions.Value.MaxFailedLoginAttempts,
                now.Add(_securityOptions.Value.LockoutDuration),
                now,
                cancellationToken);

            var lockedOut = state.LockoutEnd is { } lockoutEnd && lockoutEnd > now;

            await _auditWriter.WriteAsync(
                user.Id,
                lockedOut ? AuditEventType.LoginLockedOut : AuditEventType.LoginFailed,
                false,
                new { reason = "wrong_password", attempts = state.FailedAttempts },
                cancellationToken);

            return Result<AuthResponse>.Failure(lockedOut ? AuthErrors.AccountLocked : AuthErrors.InvalidCredentials);
        }

        if (_securityOptions.Value.RequireConfirmedEmailForLogin && !user.IsEmailConfirmed)
        {
            await _auditWriter.WriteAsync(user.Id, AuditEventType.LoginFailed, false, new { reason = "email_not_confirmed" }, cancellationToken);
            return Result<AuthResponse>.Failure(AuthErrors.EmailNotConfirmed);
        }

        await _users.RecordSuccessfulLoginAsync(user.Id, now, cancellationToken);
        var session = await _sessionFactory.CreateAsync(user, null, cancellationToken);

        /* Другие устройства пользователя обновят список открытых сессий */
        await _sessionsNotifier.SessionsChangedAsync(user.Id, cancellationToken);

        await _auditWriter.WriteAsync(user.Id, AuditEventType.LoginSucceeded, true, cancellationToken: cancellationToken);

        return Result<AuthResponse>.Success(session.Response);
    }
}
