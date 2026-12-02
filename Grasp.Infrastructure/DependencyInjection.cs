using Grasp.Application.Modules.Auditing;
using Grasp.Application.Modules.Auth.Abstractions;
using Grasp.Application.Common.Abstractions;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Infrastructure.Modules.Auditing.Persistence;
using Grasp.Infrastructure.Modules.Auth.Email;
using Grasp.Infrastructure.Modules.Auth.Persistence.Repositories;
using Grasp.Infrastructure.Modules.Auth.Security;
using Grasp.Infrastructure.Common.Migrations;
using Grasp.Infrastructure.Common.Persistence;
using Grasp.Infrastructure.Common.Time;
using Grasp.Infrastructure.Modules.Roles.Persistence;
using Grasp.Infrastructure.Modules.Preferences.Persistence;
using Grasp.Infrastructure.Modules.Users.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Grasp.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Строка подключения ConnectionStrings:Postgres не задана. " +
                "Для Docker она берётся из infra/postgres/.env, для локального запуска — " +
                "из Grasp.Api/appsettings.Development.json, User Secrets или переменной ConnectionStrings__Postgres.");
        }

        DapperTypeHandlers.Register();

        services.AddSingleton(_ => CreateDataSource(connectionString));
        services.AddScoped<DbSession>();
        services.AddScoped<IUnitOfWork, NpgsqlUnitOfWork>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IUserTokenRepository, UserTokenRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IUserPreferencesRepository, UserPreferencesRepository>();

        services.AddOptions<MigrationOptions>().Bind(configuration.GetSection(MigrationOptions.SectionName));
        services.AddSingleton<IDatabaseMigrator, DatabaseMigrator>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IAccessTokenGenerator, JwtAccessTokenGenerator>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddSingleton<ISecurityStampValidator, SecurityStampValidator>();
        services.AddScoped<ISessionValidator, SessionValidator>();
        services.AddSingleton<IEmailSender, NoOpEmailSender>();

        return services;
    }

    private static NpgsqlDataSource CreateDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        var connectionStringBuilder = builder.ConnectionStringBuilder;

        if (string.IsNullOrWhiteSpace(connectionStringBuilder.ApplicationName))
        {
            connectionStringBuilder.ApplicationName = "grasp";
        }

        if (connectionStringBuilder.CommandTimeout <= 0)
        {
            connectionStringBuilder.CommandTimeout = 30;
        }

        return builder.Build();
    }
}
