using Grasp.Infrastructure.Common.Persistence;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Roles;
using Dapper;

namespace Grasp.Infrastructure.Modules.Roles.Persistence;

internal sealed class RoleRepository : IRoleRepository
{
    private const string RoleSelect = """
        SELECT r.id AS Id,
               r.name AS Name,
               r.description AS Description,
               COALESCE(array_agg(rp.permission_code ORDER BY rp.permission_code)
                        FILTER (WHERE rp.permission_code IS NOT NULL), '{}'::varchar[]) AS Permissions
        FROM auth.roles r
        LEFT JOIN auth.role_permissions rp ON rp.role_id = r.id
        """;

    private readonly DbSession _session;

    public RoleRepository(DbSession session)
    {
        _session = session;
    }

    public async Task<IReadOnlyList<Role>> ListAsync(CancellationToken cancellationToken)
    {
        var sql = $"{RoleSelect} GROUP BY r.id, r.name, r.description ORDER BY r.name";

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var roles = await connection.QueryAsync<Role>(new CommandDefinition(
            sql,
            transaction: _session.Transaction,
            cancellationToken: cancellationToken));

        return roles.ToArray();
    }

    public async Task<Role?> FindByNameAsync(string name, CancellationToken cancellationToken)
    {
        var sql = $"{RoleSelect} WHERE r.name = @name GROUP BY r.id, r.name, r.description LIMIT 1";

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Role>(new CommandDefinition(
            sql,
            new { name },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<bool> AssignAsync(Guid userId, string roleName, DateTimeOffset now, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO auth.user_roles (user_id, role_id, assigned_at)
            SELECT @userId, r.id, @now
            FROM auth.roles r
            WHERE r.name = @roleName
            ON CONFLICT (user_id, role_id) DO NOTHING
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var affected = await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, roleName, now },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return affected > 0;
    }
}
