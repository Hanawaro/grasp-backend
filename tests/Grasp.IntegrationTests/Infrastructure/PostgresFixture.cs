using Grasp.Infrastructure;
using Grasp.Infrastructure.Common.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Grasp.IntegrationTests.Infrastructure;

public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder()
            .WithImage("postgres:16-alpine")
            .WithDatabase("grasp_test")
            .WithUsername("auth")
            .WithPassword("auth_test_password")
            .Build();

        await _container.StartAsync();
        ConnectionString = _container.GetConnectionString();

        await MigrateAsync();
    }

    public async Task MigrateAsync()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = ConnectionString
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>().MigrateAsync(CancellationToken.None);
    }

    public async Task<int> GetAppliedMigrationsCountAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand("SELECT count(*)::int FROM auth.schema_migrations", connection);
        return (int)(await command.ExecuteScalarAsync() ?? 0);
    }

    public async Task AssignAdminRoleAsync(string email)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            INSERT INTO auth.user_roles (user_id, role_id)
            SELECT u.id, r.id
            FROM auth.users u
            CROSS JOIN auth.roles r
            WHERE u.normalized_email = @email
              AND r.name = 'admin'
            ON CONFLICT (user_id, role_id) DO NOTHING
            """,
            connection);

        command.Parameters.AddWithValue("email", email.ToUpperInvariant());
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
