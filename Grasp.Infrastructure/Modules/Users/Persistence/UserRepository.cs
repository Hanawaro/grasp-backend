using Grasp.Infrastructure.Common.Persistence;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Users;
using Dapper;

namespace Grasp.Infrastructure.Modules.Users.Persistence;

internal sealed class UserRepository : IUserRepository
{
    private const string UserColumns = """
        id AS Id,
        email AS Email,
        normalized_email AS NormalizedEmail,
        password_hash AS PasswordHash,
        status AS Status,
        email_confirmed_at AS EmailConfirmedAt,
        failed_login_attempts AS FailedLoginAttempts,
        lockout_end AS LockoutEnd,
        last_login_at AS LastLoginAt,
        security_stamp AS SecurityStamp,
        password_changed_at AS PasswordChangedAt,
        created_at AS CreatedAt,
        updated_at AS UpdatedAt
        """;

    private readonly DbSession _session;

    public UserRepository(DbSession session)
    {
        _session = session;
    }

    public async Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(new CommandDefinition(
            $"SELECT {UserColumns} FROM auth.users WHERE id = @userId LIMIT 1",
            new { userId },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<User?> FindByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<User>(new CommandDefinition(
            $"SELECT {UserColumns} FROM auth.users WHERE normalized_email = @normalizedEmail LIMIT 1",
            new { normalizedEmail },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> TryInsertAsync(User user, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO auth.users (id, email, normalized_email, password_hash, status, security_stamp,
                               password_changed_at, created_at, updated_at)
            VALUES (@id, @email, @normalizedEmail, @passwordHash, @status, @securityStamp,
                    @passwordChangedAt, @createdAt, @updatedAt)
            ON CONFLICT (normalized_email) DO NOTHING
            RETURNING id
            """;

        var parameters = new
        {
            id = user.Id,
            email = user.Email,
            normalizedEmail = user.NormalizedEmail,
            passwordHash = user.PasswordHash,
            status = user.Status.ToDbValue(),
            securityStamp = user.SecurityStamp,
            passwordChangedAt = user.PasswordChangedAt,
            createdAt = user.CreatedAt,
            updatedAt = user.UpdatedAt
        };

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var insertedId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            sql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        return insertedId.HasValue;
    }

    public async Task<FailedLoginState> RegisterFailedLoginAsync(
        Guid userId,
        int maxFailedAttempts,
        DateTimeOffset lockoutEnd,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Один атомарный UPDATE: инкремент истёкших попыток и установка блокировки
        // не могут разъехаться при параллельных логинах.
        const string sql = """
            UPDATE auth.users
            SET failed_login_attempts = failed_login_attempts + 1,
                lockout_end = CASE
                    WHEN failed_login_attempts + 1 >= @maxFailedAttempts THEN @lockoutEnd
                    ELSE lockout_end
                END,
                updated_at = @now
            WHERE id = @userId
            RETURNING failed_login_attempts AS FailedAttempts, lockout_end AS LockoutEnd
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<FailedLoginRow>(new CommandDefinition(
            sql,
            new { userId, maxFailedAttempts, lockoutEnd, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return new FailedLoginState(
            row.FailedAttempts,
            row.LockoutEnd is { } value ? new DateTimeOffset(value, TimeSpan.Zero) : null);
    }

    /// <summary>Dapper материализует record только при точном совпадении типов,
    /// а timestamptz читается как DateTime, поэтому строка маппится в класс.</summary>
    private sealed class FailedLoginRow
    {
        public int FailedAttempts { get; set; }

        public DateTime? LockoutEnd { get; set; }
    }

    public async Task RecordSuccessfulLoginAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.users
            SET failed_login_attempts = 0,
                lockout_end = NULL,
                last_login_at = @now,
                updated_at = @now
            WHERE id = @userId
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, now },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> ChangePasswordAsync(
        Guid userId,
        string passwordHash,
        Guid securityStamp,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.users
            SET password_hash = @passwordHash,
                password_changed_at = @now,
                security_stamp = @securityStamp,
                failed_login_attempts = 0,
                lockout_end = NULL,
                updated_at = @now
            WHERE id = @userId
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, passwordHash, securityStamp, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<bool> ConfirmEmailAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.users
            SET email_confirmed_at = COALESCE(email_confirmed_at, @now),
                updated_at = @now
            WHERE id = @userId
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<bool> UpdateStatusAsync(
        Guid userId,
        UserStatus status,
        Guid securityStamp,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.users
            SET status = @status,
                security_stamp = @securityStamp,
                updated_at = @now
            WHERE id = @userId
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, status = status.ToDbValue(), securityStamp, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<bool> RotateSecurityStampAsync(
        Guid userId,
        Guid securityStamp,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE auth.users
            SET security_stamp = @securityStamp,
                updated_at = @now
            WHERE id = @userId
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, securityStamp, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.name
            FROM auth.user_roles ur
            JOIN auth.roles r ON r.id = ur.role_id
            WHERE ur.user_id = @userId
            ORDER BY r.name
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var roles = await connection.QueryAsync<string>(new CommandDefinition(
            sql,
            new { userId },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return roles.ToArray();
    }

    public async Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT DISTINCT p.code
            FROM auth.user_roles ur
            JOIN auth.role_permissions rp ON rp.role_id = ur.role_id
            JOIN auth.permissions p ON p.code = rp.permission_code
            WHERE ur.user_id = @userId
            ORDER BY p.code
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var permissions = await connection.QueryAsync<string>(new CommandDefinition(
            sql,
            new { userId },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return permissions.ToArray();
    }

    public async Task<(IReadOnlyList<User> Items, int Total)> ListAsync(
        int skip,
        int take,
        string? search,
        CancellationToken cancellationToken)
    {
        const string countSql = """
            SELECT count(*)::int
            FROM auth.users
            WHERE (@search::text IS NULL OR strpos(normalized_email, @search) > 0)
            """;

        var parameters = new DynamicParameters();
        parameters.Add("search", search, System.Data.DbType.String);
        parameters.Add("skip", skip, System.Data.DbType.Int32);
        parameters.Add("take", take, System.Data.DbType.Int32);

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);

        var total = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            countSql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        var itemsSql = $"""
            SELECT {UserColumns}
            FROM auth.users
            WHERE (@search::text IS NULL OR strpos(normalized_email, @search) > 0)
            ORDER BY created_at DESC, id
            LIMIT @take OFFSET @skip
            """;

        var items = await connection.QueryAsync<User>(new CommandDefinition(
            itemsSql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        return (items.ToArray(), total);
    }
}
