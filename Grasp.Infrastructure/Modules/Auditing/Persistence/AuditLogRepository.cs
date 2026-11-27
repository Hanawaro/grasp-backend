using Grasp.Infrastructure.Common.Persistence;
using System.Data;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Auditing;
using Dapper;

namespace Grasp.Infrastructure.Modules.Auditing.Persistence;

internal sealed class AuditLogRepository : IAuditLogRepository
{
    private const string AuditColumns = """
        id AS Id,
        user_id AS UserId,
        event_type AS EventType,
        succeeded AS Succeeded,
        host(ip_address) AS IpAddress,
        metadata::text AS Metadata,
        created_at AS CreatedAt
        """;

    private readonly DbSession _session;

    public AuditLogRepository(DbSession session)
    {
        _session = session;
    }

    public async Task AddAsync(AuditLog log, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO auth.audit_logs (user_id, event_type, succeeded, ip_address, user_agent, metadata, created_at)
            VALUES (@userId, @eventType, @succeeded, @ipAddress::inet, @userAgent, @metadata::jsonb, @createdAt)
            """;

        var parameters = new DynamicParameters();
        parameters.WithGuid("userId", log.UserId);
        parameters.WithText("eventType", log.EventType.ToDbValue());
        parameters.Add("succeeded", log.Succeeded, DbType.Boolean);
        parameters.WithInet("ipAddress", log.IpAddress);
        parameters.WithText("userAgent", log.UserAgent.Truncate(512));
        parameters.WithText("metadata", log.Metadata);
        parameters.Add("createdAt", log.CreatedAt, DbType.DateTimeOffset);

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));
    }

    public async Task<(IReadOnlyList<AuditLog> Items, int Total)> ListAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        const string whereClause = """
            WHERE (@eventType::text IS NULL OR event_type = @eventType)
              AND (@userId::uuid IS NULL OR user_id = @userId)
              AND (@from::timestamptz IS NULL OR created_at >= @from)
              AND (@to::timestamptz IS NULL OR created_at < @to)
            """;

        var parameters = new DynamicParameters();
        parameters.WithText("eventType", filter.EventType?.ToDbValue());
        parameters.WithGuid("userId", filter.UserId);
        parameters.WithDateTimeOffset("from", filter.From);
        parameters.WithDateTimeOffset("to", filter.To);
        parameters.WithInt("take", filter.Take);
        parameters.WithInt("skip", filter.Skip);

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);

        var total = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT count(*)::int FROM auth.audit_logs {whereClause}",
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        var items = await connection.QueryAsync<AuditLog>(new CommandDefinition(
            $"SELECT {AuditColumns} FROM auth.audit_logs {whereClause} ORDER BY created_at DESC, id DESC LIMIT @take OFFSET @skip",
            parameters,
            _session.Transaction,
            cancellationToken: cancellationToken));

        return (items.ToArray(), total);
    }
}
