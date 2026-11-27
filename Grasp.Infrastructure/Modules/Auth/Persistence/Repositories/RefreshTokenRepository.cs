using Grasp.Infrastructure.Common.Persistence;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Tokens;
using Dapper;

namespace Grasp.Infrastructure.Modules.Auth.Persistence.Repositories;

internal sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private const string TokenColumns = """
        id AS Id,
        user_id AS UserId,
        token_hash AS TokenHash,
        created_at AS CreatedAt,
        expires_at AS ExpiresAt,
        revoked_at AS RevokedAt,
        replaced_by_token_id AS ReplacedByTokenId,
        revocation_reason AS RevocationReason,
        host(ip_address) AS IpAddress,
        user_agent AS UserAgent
        """;

    private readonly DbSession _session;

    public RefreshTokenRepository(DbSession session)
    {
        _session = session;
    }

    public async Task InsertAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO auth.refresh_tokens (id, user_id, token_hash, created_at, expires_at, ip_address, user_agent)
            VALUES (@id, @userId, @tokenHash, @createdAt, @expiresAt, @ipAddress::inet, @userAgent)
            """;

        var parameters = new DynamicParameters();
        parameters.Add("id", token.Id);
        parameters.Add("userId", token.UserId);
        parameters.Add("tokenHash", token.TokenHash);
        parameters.Add("createdAt", token.CreatedAt);
        parameters.Add("expiresAt", token.ExpiresAt);
        parameters.WithInet("ipAddress", token.IpAddress);
        parameters.WithText("userAgent", token.UserAgent.Truncate(512));

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<RefreshToken?> FindByHashForUpdateAsync(string tokenHash, CancellationToken cancellationToken)
    {
        var sql = $"SELECT {TokenColumns} FROM auth.refresh_tokens WHERE token_hash = @tokenHash FOR UPDATE";

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<RefreshToken>(new CommandDefinition(
            sql,
            new { tokenHash },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> RevokeAsync(
        Guid tokenId,
        string reason,
        Guid? replacedByTokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.refresh_tokens
            SET revoked_at = @now,
                revocation_reason = @reason,
                replaced_by_token_id = @replacedByTokenId
            WHERE id = @tokenId
              AND revoked_at IS NULL
            """;

        var parameters = new DynamicParameters();
        parameters.Add("tokenId", tokenId);
        parameters.Add("reason", reason);
        parameters.Add("replacedByTokenId", replacedByTokenId, System.Data.DbType.Guid);
        parameters.Add("now", now);

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<int> RevokeAllForUserAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.refresh_tokens
            SET revoked_at = @now,
                revocation_reason = @reason
            WHERE user_id = @userId
              AND revoked_at IS NULL
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, reason, now },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }
}
