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
        session_id AS SessionId,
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
            INSERT INTO auth.refresh_tokens (id, user_id, session_id, token_hash, created_at, expires_at, ip_address, user_agent)
            VALUES (@id, @userId, @sessionId, @tokenHash, @createdAt, @expiresAt, @ipAddress::inet, @userAgent)
            """;

        var parameters = new DynamicParameters();
        parameters.Add("id", token.Id);
        parameters.Add("userId", token.UserId);
        parameters.Add("sessionId", token.SessionId);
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

    public async Task<IReadOnlyList<ActiveSession>> GetActiveSessionsAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                session_id AS "SessionId",
                min(created_at) AS "CreatedAt",
                max(created_at) AS "LastActiveAt",
                max(expires_at) AS "ExpiresAt",
                (array_agg(host(ip_address) ORDER BY created_at DESC) FILTER (WHERE ip_address IS NOT NULL))[1] AS "IpAddress",
                (array_agg(user_agent ORDER BY created_at DESC) FILTER (WHERE user_agent IS NOT NULL))[1] AS "UserAgent"
            FROM auth.refresh_tokens
            WHERE user_id = @userId
              AND revoked_at IS NULL
              AND expires_at > @now
            GROUP BY session_id
            ORDER BY max(created_at) DESC
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<SessionRow>(new CommandDefinition(
            sql,
            new { userId, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return rows
            .Select(row => new ActiveSession(
                row.SessionId,
                AsUtc(row.CreatedAt),
                AsUtc(row.LastActiveAt),
                AsUtc(row.ExpiresAt),
                row.IpAddress,
                row.UserAgent))
            .ToList();
    }

    private static DateTimeOffset AsUtc(DateTime value)
        => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    /// <summary>Строка запроса: Npgsql отдаёт timestamptz как DateTime.</summary>
    private sealed class SessionRow
    {
        public Guid SessionId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActiveAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
    }

    public async Task<bool> RevokeSessionAsync(
        Guid userId,
        Guid sessionId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.refresh_tokens
            SET revoked_at = @now,
                revocation_reason = @reason
            WHERE user_id = @userId
              AND session_id = @sessionId
              AND revoked_at IS NULL
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, sessionId, reason, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<int> RevokeAllExceptAsync(
        Guid userId,
        Guid? keepSessionId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.refresh_tokens
            SET revoked_at = @now,
                revocation_reason = @reason
            WHERE user_id = @userId
              AND revoked_at IS NULL
              AND (@keepSessionId IS NULL OR session_id <> @keepSessionId)
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, keepSessionId, reason, now },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> IsSessionActiveAsync(
        Guid userId,
        Guid sessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM auth.refresh_tokens
                WHERE user_id = @userId
                  AND session_id = @sessionId
                  AND revoked_at IS NULL
                  AND expires_at > @now
            )
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { userId, sessionId, now },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }
}
