using Grasp.Domain.Modules.Auth.Tokens;

namespace Grasp.Application.Common.Abstractions.Persistence;

public interface IRefreshTokenRepository
{
    Task InsertAsync(RefreshToken token, CancellationToken cancellationToken);

    /// <summary>SELECT ... FOR UPDATE: строка блокируется до конца транзакции UoW.</summary>
    Task<RefreshToken?> FindByHashForUpdateAsync(string tokenHash, CancellationToken cancellationToken);

    Task<bool> RevokeAsync(
        Guid tokenId,
        string reason,
        Guid? replacedByTokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<int> RevokeAllForUserAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IUserTokenRepository
{
    Task InsertAsync(UserToken token, CancellationToken cancellationToken);

    /// <summary>Атомарное «погашение» одноразового токена; true — токен был валиден.</summary>
    Task<bool> ConsumeAsync(
        Guid userId,
        UserTokenPurpose purpose,
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<int> InvalidateActiveAsync(
        Guid userId,
        UserTokenPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken);
}
