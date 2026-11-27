using System.Reflection;
using FluentValidation;
using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auditing.Mapping;
using Grasp.Application.Modules.Auth;
using Grasp.Application.Common.Behaviors;
using Grasp.Application.Modules.Roles.Mapping;
using Grasp.Application.Modules.Users.Mapping;
using Mapster;
using MapsterMapper;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Grasp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        var mappingConfig = new TypeAdapterConfig();
        UsersMapping.Register(mappingConfig);
        RolesMapping.Register(mappingConfig);
        AuditingMapping.Register(mappingConfig);

        services.AddSingleton(mappingConfig);
        services.AddScoped<IMapper, ServiceMapper>();

        services.AddAuthModule(configuration);
        services.AddAuditingModule();

        return services;
    }
}
