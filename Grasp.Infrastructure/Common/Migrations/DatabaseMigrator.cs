using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Grasp.Infrastructure.Common.Migrations;

public sealed class MigrationOptions
{
    public const string SectionName = "Migrations";

    /// <summary>Схема auth-подсистемы. Бизнес-схемы добавляются отдельными миграциями.</summary>
    public string Schema { get; set; } = "auth";
}

public interface IDatabaseMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken);

    /// <summary>Откатывает последние <paramref name="steps"/> миграции; null — все.</summary>
    Task RollbackAsync(int? steps, CancellationToken cancellationToken);
}

/// <summary>
/// Мигратор для пары .up.sql/.down.sql. Скрипты лежат в backend/db/migrations
/// и встраиваются в сборку. Advisory lock не даёт двум экземплярам приложения
/// мигрировать одновременно, журнал + checksum защищают от подмены скрипта.
/// </summary>
public sealed partial class DatabaseMigrator : IDatabaseMigrator
{
    private const long LockKey = 7_142_025_001L;
    private const string UpSuffix = ".up.sql";
    private const string DownSuffix = ".down.sql";

    private static readonly Assembly MigrationsAssembly = typeof(DatabaseMigrator).Assembly;

    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<DatabaseMigrator> _logger;
    private readonly string _quotedSchema;

    public DatabaseMigrator(
        NpgsqlDataSource dataSource,
        IOptions<MigrationOptions> options,
        ILogger<DatabaseMigrator> logger)
    {
        _dataSource = dataSource;
        _logger = logger;

        var schema = options.Value.Schema;

        if (!SchemaNameRegex().IsMatch(schema))
        {
            throw new InvalidOperationException(
                $"Некорректное имя схемы миграций '{schema}': разрешены строчные латинские буквы, цифры и подчёркивание.");
        }

        _quotedSchema = new NpgsqlCommandBuilder().QuoteIdentifier(schema);
    }

    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await AcquireLockAsync(connection, cancellationToken);

        try
        {
            await EnsureJournalAsync(connection, cancellationToken);
            var applied = await LoadAppliedAsync(connection, cancellationToken);

            foreach (var migration in LoadMigrations().Ups)
            {
                if (applied.TryGetValue(migration.Version, out var checksum))
                {
                    if (!string.Equals(checksum, migration.Checksum, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Миграция {migration.Version} уже применена, но её содержимое изменилось. " +
                            "Не редактируйте применённые миграции — добавьте новую.");
                    }

                    continue;
                }

                await ApplyAsync(connection, migration, cancellationToken);
            }
        }
        finally
        {
            await ReleaseLockAsync(connection, CancellationToken.None);
        }
    }

    public async Task RollbackAsync(int? steps, CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await AcquireLockAsync(connection, cancellationToken);

        try
        {
            await EnsureJournalAsync(connection, cancellationToken);

            var appliedVersions = await LoadAppliedVersionsAsync(connection, cancellationToken);
            if (appliedVersions.Count == 0)
            {
                _logger.LogInformation("Rollback skipped: no applied migrations in schema {Schema}", _quotedSchema);
                return;
            }

            var downScripts = LoadMigrations().Downs;
            var take = steps is null or <= 0 ? appliedVersions.Count : Math.Min(steps.Value, appliedVersions.Count);

            foreach (var version in appliedVersions.Take(take))
            {
                if (!downScripts.TryGetValue(version, out var script))
                {
                    throw new InvalidOperationException(
                        $"Для миграции {version} нет down-скрипта. Добавьте {version}.down.sql.");
                }

                await RollbackAsync(connection, version, script, cancellationToken);
            }
        }
        finally
        {
            await ReleaseLockAsync(connection, CancellationToken.None);
        }
    }

    private async Task ApplyAsync(NpgsqlConnection connection, Migration migration, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Applying migration {Version}", migration.Version);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var script = new NpgsqlCommand(migration.Script, connection, transaction))
        {
            script.CommandTimeout = 120;
            await script.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var journal = new NpgsqlCommand(
            $"""
            INSERT INTO {_quotedSchema}.schema_migrations (version, checksum, applied_at, applied_by)
            VALUES (@version, @checksum, now(), current_user)
            """,
            connection,
            transaction))
        {
            journal.Parameters.AddWithValue("version", migration.Version);
            journal.Parameters.AddWithValue("checksum", migration.Checksum);
            await journal.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Applied migration {Version}", migration.Version);
    }

    private async Task RollbackAsync(
        NpgsqlConnection connection,
        string version,
        string scriptText,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Rolling back migration {Version}", version);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var script = new NpgsqlCommand(scriptText, connection, transaction))
        {
            script.CommandTimeout = 120;
            await script.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var journal = new NpgsqlCommand(
            $"DELETE FROM {_quotedSchema}.schema_migrations WHERE version = @version",
            connection,
            transaction))
        {
            journal.Parameters.AddWithValue("version", version);
            await journal.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Rolled back migration {Version}", version);
    }

    private async Task EnsureJournalAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using (var schema = new NpgsqlCommand($"CREATE SCHEMA IF NOT EXISTS {_quotedSchema}", connection))
        {
            await schema.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var journal = new NpgsqlCommand(
            $"""
            CREATE TABLE IF NOT EXISTS {_quotedSchema}.schema_migrations (
                version varchar(200) PRIMARY KEY,
                checksum varchar(64) NOT NULL,
                applied_at timestamptz NOT NULL DEFAULT now(),
                applied_by varchar(128) NOT NULL DEFAULT current_user
            )
            """,
            connection);

        await journal.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<Dictionary<string, string>> LoadAppliedAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        await using var command = new NpgsqlCommand(
            $"SELECT version, checksum FROM {_quotedSchema}.schema_migrations",
            connection);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            result[reader.GetString(0)] = reader.GetString(1);
        }

        return result;
    }

    private async Task<IReadOnlyList<string>> LoadAppliedVersionsAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken)
    {
        var result = new List<string>();

        await using var command = new NpgsqlCommand(
            $"SELECT version FROM {_quotedSchema}.schema_migrations ORDER BY applied_at DESC, version DESC",
            connection);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    private static (IReadOnlyList<Migration> Ups, IReadOnlyDictionary<string, string> Downs) LoadMigrations()
    {
        var ups = new List<Migration>();
        var downs = new Dictionary<string, string>(StringComparer.Ordinal);

        var resourceNames = MigrationsAssembly
            .GetManifestResourceNames()
            .Where(name => name.EndsWith(UpSuffix, StringComparison.Ordinal)
                           || name.EndsWith(DownSuffix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal);

        foreach (var resourceName in resourceNames)
        {
            var isUp = resourceName.EndsWith(UpSuffix, StringComparison.Ordinal);
            var suffix = isUp ? UpSuffix : DownSuffix;
            var version = resourceName[..^suffix.Length].Split('.').Last();
            var script = ReadScript(resourceName);

            if (isUp)
            {
                ups.Add(new Migration(version, script, ComputeChecksum(script)));
            }
            else
            {
                downs[version] = script;
            }
        }

        return (ups, downs);
    }

    private static string ReadScript(string resourceName)
    {
        using var stream = MigrationsAssembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Не найден ресурс миграции {resourceName}.");

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string ComputeChecksum(string script)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(script));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task AcquireLockAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", connection);
        command.Parameters.AddWithValue("key", LockKey);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ReleaseLockAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
        command.Parameters.AddWithValue("key", LockKey);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [GeneratedRegex("^[a-z_][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaNameRegex();

    private sealed record Migration(string Version, string Script, string Checksum);
}
