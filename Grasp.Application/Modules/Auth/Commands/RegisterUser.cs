using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Roles;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record RegisterUserCommand(string Email, string Password)
    : IRequest<Result<RegisterUserResponse>>, ITransactionalRequest;

public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator(IOptions<AuthSecurityOptions> options)
    {
        var minLength = options.Value.PasswordMinLength;

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email обязателен.")
            .MaximumLength(320).WithMessage("Email длиннее 320 символов.")
            .EmailAddress().WithMessage("Некорректный email.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Пароль обязателен.")
            .MaximumLength(128).WithMessage("Пароль длиннее 128 символов.")
            .Must(password => PasswordRules.IsStrongEnough(password, minLength))
            .WithMessage($"Пароль должен быть не короче {minLength} символов и содержать буквы и цифры.");
    }
}

public sealed class RegisterUserCommandHandler : IRequestHandler<RegisterUserCommand, Result<RegisterUserResponse>>
{
    private readonly IUserRepository _users;
    private readonly IRoleRepository _roles;
    private readonly IUserTokenRepository _userTokens;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IEmailSender _emailSender;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;
    private readonly IOptions<AuthSecurityOptions> _securityOptions;

    public RegisterUserCommandHandler(
        IUserRepository users,
        IRoleRepository roles,
        IUserTokenRepository userTokens,
        IPasswordHasher passwordHasher,
        IRefreshTokenGenerator refreshTokenGenerator,
        IEmailSender emailSender,
        IAuditWriter auditWriter,
        IClock clock,
        IOptions<AuthSecurityOptions> securityOptions)
    {
        _users = users;
        _roles = roles;
        _userTokens = userTokens;
        _passwordHasher = passwordHasher;
        _refreshTokenGenerator = refreshTokenGenerator;
        _emailSender = emailSender;
        _auditWriter = auditWriter;
        _clock = clock;
        _securityOptions = securityOptions;
    }

    public async Task<Result<RegisterUserResponse>> Handle(RegisterUserCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var emailConfirmationRequired = _securityOptions.Value.RequireConfirmedEmailForLogin;
        var user = User.Create(request.Email, _passwordHasher.Hash(request.Password), now);

        if (!await _users.TryInsertAsync(user, cancellationToken))
        {
            await _auditWriter.WriteAsync(null, AuditEventType.UserRegistered, false, new { reason = "email_taken" }, cancellationToken);
            return Result<RegisterUserResponse>.Failure(AuthErrors.EmailAlreadyRegistered);
        }

        await _roles.AssignAsync(user.Id, RoleNames.User, now, cancellationToken);

        var generated = _refreshTokenGenerator.Generate();
        await _userTokens.InvalidateActiveAsync(user.Id, UserTokenPurpose.EmailVerification, now, cancellationToken);
        await _userTokens.InsertAsync(
            new UserToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Purpose = UserTokenPurpose.EmailVerification,
                TokenHash = generated.Hash,
                CreatedAt = now,
                ExpiresAt = now.Add(_securityOptions.Value.EmailConfirmationTokenLifetime)
            },
            cancellationToken);

        await _emailSender.SendEmailConfirmationAsync(user.Email, generated.Token, cancellationToken);
        await _auditWriter.WriteAsync(user.Id, AuditEventType.UserRegistered, true, new { requiresEmailConfirmation = emailConfirmationRequired }, cancellationToken);

        return Result<RegisterUserResponse>.Success(new RegisterUserResponse(user.Id, emailConfirmationRequired));
    }
}
