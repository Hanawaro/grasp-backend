using Grasp.Infrastructure.Common.Persistence;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Tokens;
using Dapper;

namespace Grasp.Infrastructure.Modules.Auth.Persistence.Repositories;

internal sealed class UserTokenRepository : IUserTokenRepository
{
    private readonly DbSession _session;

    public UserTokenRepository(DbSession session)
    {
        _session = session;
    }

    public async Task InsertAsync(UserToken token, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO auth.user_tokens (id, user_id, purpose, token_hash, created_at, expires_at)
            VALUES (@id, @userId, @purpose, @tokenHash, @createdAt, @expiresAt)
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                id = token.Id,
                userId = token.UserId,
                purpose = token.Purpose.ToDbValue(),
                tokenHash = token.TokenHash,
                createdAt = token.CreatedAt,
                expiresAt = token.ExpiresAt
            },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> ConsumeAsync(
        Guid userId,
        UserTokenPurpose purpose,
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Атомарное погашение: два параллельных запроса с одним токеном
        // получат строку только один раз.
        const string sql = """
            UPDATE auth.user_tokens
            SET consumed_at = @now
            WHERE user_id = @userId
              AND purpose = @purpose
              AND token_hash = @tokenHash
              AND consumed_at IS NULL
              AND expires_at > @now
            RETURNING id
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var consumedId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            sql,
            new { userId, purpose = purpose.ToDbValue(), tokenHash, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return consumedId.HasValue;
    }

    public async Task<int> InvalidateActiveAsync(
        Guid userId,
        UserTokenPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.user_tokens
            SET consumed_at = @now
            WHERE user_id = @userId
              AND purpose = @purpose
              AND consumed_at IS NULL
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, purpose = purpose.ToDbValue(), now },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }
}
