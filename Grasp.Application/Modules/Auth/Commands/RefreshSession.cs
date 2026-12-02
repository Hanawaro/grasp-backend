using Grasp.Application.Modules.Auth;
using Grasp.Application.Common;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Security;
using Grasp.Application.Modules.Auth.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using FluentValidation;
using MediatR;

namespace Grasp.Application.Modules.Auth.Commands;

public sealed record RefreshSessionCommand(string RefreshToken) : IRequest<Result<AuthResponse>>, ITransactionalRequest;

public sealed class RefreshSessionCommandValidator : AbstractValidator<RefreshSessionCommand>
{
    public RefreshSessionCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}

/// <summary>
/// Ротация refresh-токена. Строка токена читается с FOR UPDATE, поэтому два
/// параллельных refresh с одним токеном выстраиваются в очередь, а повторное
/// использование уже отозванного токена трактуется как компрометация.
/// </summary>
public sealed class RefreshSessionCommandHandler : IRequestHandler<RefreshSessionCommand, Result<AuthResponse>>
{
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IUserRepository _users;
    private readonly IAuthSessionFactory _sessionFactory;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IAuditWriter _auditWriter;
    private readonly IClock _clock;

    public RefreshSessionCommandHandler(
        IRefreshTokenRepository refreshTokens,
        IUserRepository users,
        IAuthSessionFactory sessionFactory,
        IRefreshTokenGenerator refreshTokenGenerator,
        IAuditWriter auditWriter,
        IClock clock)
    {
        _refreshTokens = refreshTokens;
        _users = users;
        _sessionFactory = sessionFactory;
        _refreshTokenGenerator = refreshTokenGenerator;
        _auditWriter = auditWriter;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var tokenHash = _refreshTokenGenerator.Hash(request.RefreshToken.Trim());
        var token = await _refreshTokens.FindByHashForUpdateAsync(tokenHash, cancellationToken);

        if (token is null)
        {
            return Result<AuthResponse>.Failure(AuthErrors.InvalidRefreshToken);
        }

        if (token.IsReused)
        {
            /*
             * Повтор уже ротированного токена закрывает только его сессию.
             * Раньше здесь отзывались ВСЕ сессии пользователя, и одна вкладка
             * со старым токеном (или гонка refresh на устройстве) выкидывала
             * из аккаунта телефон, планшет и компьютер одновременно.
             */
            await _refreshTokens.RevokeSessionAsync(
                token.UserId,
                token.SessionId,
                TokenRevocationReasons.ReuseDetected,
                now,
                cancellationToken);

            await _auditWriter.WriteAsync(
                token.UserId,
                AuditEventType.RefreshTokenReuseDetected,
                false,
                new { refreshTokenId = token.Id, sessionId = token.SessionId },
                cancellationToken);

            return Result<AuthResponse>.Failure(AuthErrors.RefreshTokenReuse);
        }

        if (!token.IsActive(now))
        {
            return Result<AuthResponse>.Failure(AuthErrors.RefreshTokenExpired);
        }

        var user = await _users.FindByIdAsync(token.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result<AuthResponse>.Failure(AuthErrors.InvalidRefreshToken);
        }

        var session = await _sessionFactory.CreateAsync(user, token.SessionId, cancellationToken);

        await _refreshTokens.RevokeAsync(
            token.Id,
            TokenRevocationReasons.Rotated,
            session.RefreshToken.Id,
            now,
            cancellationToken);

        await _auditWriter.WriteAsync(user.Id, AuditEventType.TokenRefreshed, true, cancellationToken: cancellationToken);

        return Result<AuthResponse>.Success(session.Response);
    }
}
