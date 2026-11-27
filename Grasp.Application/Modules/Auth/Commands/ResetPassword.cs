using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record ResetPasswordCommand(string Email, string Token, string NewPassword)
    : IRequest<Result>, ITransactionalRequest;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator(IOptions<AuthSecurityOptions> options)
    {
        var minLength = options.Value.PasswordMinLength;

        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MaximumLength(128)
            .Must(password => PasswordRules.IsStrongEnough(password, minLength))
            .WithMessage($"Пароль должен быть не короче {minLength} символов и содержать буквы и цифры.");
    }
}

public sealed class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IUserTokenRepository _userTokens;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public ResetPasswordCommandHandler(
        IUserRepository users,
        IUserTokenRepository userTokens,
        IRefreshTokenRepository refreshTokens,
        IPasswordHasher passwordHasher,
        IRefreshTokenGenerator refreshTokenGenerator,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _users = users;
        _userTokens = userTokens;
        _refreshTokens = refreshTokens;
        _passwordHasher = passwordHasher;
        _refreshTokenGenerator = refreshTokenGenerator;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByNormalizedEmailAsync(EmailNormalizer.Normalize(request.Email), cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result.Failure(AuthErrors.InvalidToken);
        }

        var now = _clock.UtcNow;
        var consumed = await _userTokens.ConsumeAsync(
            user.Id,
            UserTokenPurpose.PasswordReset,
            _refreshTokenGenerator.Hash(request.Token.Trim()),
            now,
            cancellationToken);

        if (!consumed)
        {
            await _auditWriter.WriteAsync(user.Id, AuditEventType.PasswordResetCompleted, false, new { reason = "invalid_token" }, cancellationToken);
            return Result.Failure(AuthErrors.InvalidToken);
        }

        await _users.ChangePasswordAsync(user.Id, _passwordHasher.Hash(request.NewPassword), Guid.NewGuid(), now, cancellationToken);
        await _refreshTokens.RevokeAllForUserAsync(user.Id, TokenRevocationReasons.PasswordChanged, now, cancellationToken);
        await _auditWriter.WriteAsync(user.Id, AuditEventType.PasswordResetCompleted, true, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
