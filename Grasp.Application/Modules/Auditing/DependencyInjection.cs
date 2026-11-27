using Microsoft.Extensions.DependencyInjection;

namespace Grasp.Application.Modules.Auditing;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditingModule(this IServiceCollection services)
    {
        services.AddScoped<IAuditWriter, AuditWriter>();
        return services;
    }
}
