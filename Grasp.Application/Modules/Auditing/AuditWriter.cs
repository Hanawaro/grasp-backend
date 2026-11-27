using System.Text.Json;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Domain.Modules.Auth.Auditing;

namespace Grasp.Application.Modules.Auditing;

public interface IAuditWriter
{
    Task WriteAsync(
        Guid? userId,
        AuditEventType eventType,
        bool succeeded,
        object? metadata = null,
        CancellationToken cancellationToken = default);
}

internal sealed class AuditWriter : IAuditWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IAuditLogRepository _auditLogs;
    private readonly IClock _clock;
    private readonly IClientContext _clientContext;

    public AuditWriter(IAuditLogRepository auditLogs, IClock clock, IClientContext clientContext)
    {
        _auditLogs = auditLogs;
        _clock = clock;
        _clientContext = clientContext;
    }

    public Task WriteAsync(
        Guid? userId,
        AuditEventType eventType,
        bool succeeded,
        object? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var log = new AuditLog
        {
            UserId = userId,
            EventType = eventType,
            Succeeded = succeeded,
            IpAddress = _clientContext.IpAddress,
            UserAgent = Truncate(_clientContext.UserAgent, 512),
            Metadata = metadata is null ? null : JsonSerializer.Serialize(metadata, SerializerOptions),
            CreatedAt = _clock.UtcNow
        };

        return _auditLogs.AddAsync(log, cancellationToken);
    }

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
