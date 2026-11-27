using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword)
    : IRequest<Result>, ITransactionalRequest;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator(IOptions<AuthSecurityOptions> options)
    {
        var minLength = options.Value.PasswordMinLength;

        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MaximumLength(128)
            .Must(password => PasswordRules.IsStrongEnough(password, minLength))
            .WithMessage($"Пароль должен быть не короче {minLength} символов и содержать буквы и цифры.");
        RuleFor(x => x.NewPassword)
            .NotEqual(x => x.CurrentPassword)
            .WithMessage("Новый пароль должен отличаться от текущего.");
    }
}

public sealed class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditWriter _auditWriter;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public ChangePasswordCommandHandler(
        IUserRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher passwordHasher,
        IAuditWriter auditWriter,
        ICurrentUser currentUser,
        IClock clock)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _passwordHasher = passwordHasher;
        _auditWriter = auditWriter;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.UserId is not { } userId)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        var user = await _users.FindByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.NotAuthenticated);
        }

        if (!_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            await _auditWriter.WriteAsync(userId, AuditEventType.PasswordChanged, false, new { reason = "wrong_current_password" }, cancellationToken);
            return Result.Failure(AuthErrors.InvalidCredentials);
        }

        if (_passwordHasher.Verify(request.NewPassword, user.PasswordHash))
        {
            return Result.Failure(AuthErrors.SamePassword);
        }

        var now = _clock.UtcNow;
        await _users.ChangePasswordAsync(userId, _passwordHasher.Hash(request.NewPassword), Guid.NewGuid(), now, cancellationToken);
        await _refreshTokens.RevokeAllForUserAsync(userId, TokenRevocationReasons.PasswordChanged, now, cancellationToken);
        await _auditWriter.WriteAsync(userId, AuditEventType.PasswordChanged, true, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
