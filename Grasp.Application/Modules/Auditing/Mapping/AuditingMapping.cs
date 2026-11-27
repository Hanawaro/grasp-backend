using Grasp.Application.Modules.Auditing.Dtos;
using Grasp.Domain.Modules.Auth.Auditing;
using Mapster;

namespace Grasp.Application.Modules.Auditing.Mapping;

public static class AuditingMapping
{
    public static void Register(TypeAdapterConfig config)
    {
        config.NewConfig<AuditLog, AuditLogDto>()
            .Map(dest => dest.EventType, src => src.EventType.ToString());
    }
}
