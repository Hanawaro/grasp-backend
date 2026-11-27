using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Options;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record ResendEmailConfirmationCommand(string Email) : IRequest<Result>, ITransactionalRequest;

public sealed class ResendEmailConfirmationCommandValidator : AbstractValidator<ResendEmailConfirmationCommand>
{
    public ResendEmailConfirmationCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
    }
}

/// <summary>
/// Всегда возвращает успех: иначе endpoint превращается в оракул существования email.
/// </summary>
public sealed class ResendEmailConfirmationCommandHandler
    : IRequestHandler<ResendEmailConfirmationCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IUserTokenRepository _userTokens;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IEmailSender _emailSender;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;
    private readonly IOptions<AuthSecurityOptions> _securityOptions;

    public ResendEmailConfirmationCommandHandler(
        IUserRepository users,
        IUserTokenRepository userTokens,
        IRefreshTokenGenerator refreshTokenGenerator,
        IEmailSender emailSender,
        IAuditWriter auditWriter,
        IClock clock,
        IOptions<AuthSecurityOptions> securityOptions)
    {
        _users = users;
        _userTokens = userTokens;
        _refreshTokenGenerator = refreshTokenGenerator;
        _emailSender = emailSender;
        _auditWriter = auditWriter;
        _clock = clock;
        _securityOptions = securityOptions;
    }

    public async Task<Result> Handle(ResendEmailConfirmationCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByNormalizedEmailAsync(EmailNormalizer.Normalize(request.Email), cancellationToken);
        if (user is null || user.IsEmailConfirmed || !user.IsActive)
        {
            return Result.Success();
        }

        var now = _clock.UtcNow;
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
        await _auditWriter.WriteAsync(user.Id, AuditEventType.EmailConfirmationSent, true, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
