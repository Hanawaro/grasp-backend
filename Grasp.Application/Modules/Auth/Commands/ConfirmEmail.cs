using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Domain.Modules.Auth.Auditing;
using Grasp.Domain.Modules.Auth.Tokens;
using Grasp.Domain.Modules.Auth.Users;
using FluentValidation;
using MediatR;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record ConfirmEmailCommand(string Email, string Token) : IRequest<Result>, ITransactionalRequest;

public sealed class ConfirmEmailCommandValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
    }
}

public sealed class ConfirmEmailCommandHandler : IRequestHandler<ConfirmEmailCommand, Result>
{
    private readonly IUserRepository _users;
    private readonly IUserTokenRepository _userTokens;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public ConfirmEmailCommandHandler(
        IUserRepository users,
        IUserTokenRepository userTokens,
        IRefreshTokenGenerator refreshTokenGenerator,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _users = users;
        _userTokens = userTokens;
        _refreshTokenGenerator = refreshTokenGenerator;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result> Handle(ConfirmEmailCommand request, CancellationToken cancellationToken)
    {
        var user = await _users.FindByNormalizedEmailAsync(EmailNormalizer.Normalize(request.Email), cancellationToken);
        if (user is null)
        {
            return Result.Failure(AuthErrors.InvalidToken);
        }

        if (user.IsEmailConfirmed)
        {
            return Result.Success();
        }

        var now = _clock.UtcNow;
        var consumed = await _userTokens.ConsumeAsync(
            user.Id,
            UserTokenPurpose.EmailVerification,
            _refreshTokenGenerator.Hash(request.Token.Trim()),
            now,
            cancellationToken);

        if (!consumed)
        {
            await _auditWriter.WriteAsync(user.Id, AuditEventType.EmailConfirmed, false, new { reason = "invalid_token" }, cancellationToken);
            return Result.Failure(AuthErrors.InvalidToken);
        }

        await _users.ConfirmEmailAsync(user.Id, now, cancellationToken);
        await _auditWriter.WriteAsync(user.Id, AuditEventType.EmailConfirmed, true, cancellationToken: cancellationToken);

        return Result.Success();
    }
}
