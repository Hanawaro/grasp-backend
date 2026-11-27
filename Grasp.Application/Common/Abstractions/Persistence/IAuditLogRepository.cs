using Grasp.Domain.Modules.Auth.Auditing;

namespace Grasp.Application.Common.Abstractions.Persistence;

public sealed record AuditLogFilter(
    AuditEventType? EventType,
    Guid? UserId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Skip,
    int Take);

public interface IAuditLogRepository
{
    Task AddAsync(AuditLog log, CancellationToken cancellationToken);

    Task<(IReadOnlyList<AuditLog> Items, int Total)> ListAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken);
}
