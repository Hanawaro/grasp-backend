namespace Grasp.Application.Modules.Auditing.Dtos;

public sealed class AuditLogDto
{
    public long Id { get; init; }
    public Guid? UserId { get; init; }
    public string EventType { get; init; } = string.Empty;
    public bool Succeeded { get; init; }
    public string? IpAddress { get; init; }
    public string? Metadata { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
