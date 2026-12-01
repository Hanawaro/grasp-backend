using Grasp.Application.Modules.Auth.Abstractions;
using Dapper;
using Npgsql;

namespace Grasp.Infrastructure.Modules.Auth.Security;

internal sealed class SecurityStampValidator : ISecurityStampValidator
{
    private const string Sql = """
        SELECT 1
        FROM auth.users
        WHERE id = @userId
          AND security_stamp = @securityStamp
          AND status = 'active'
        """;

    private readonly NpgsqlDataSource _dataSource;

    public SecurityStampValidator(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<bool> IsValidAsync(Guid userId, Guid securityStamp, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        var found = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(
            Sql,
            new { userId, securityStamp },
            cancellationToken: cancellationToken));

        return found == 1;
    }
}
