using Dapper;
using Grasp.Application.Common.Abstractions.Persistence;
using Grasp.Infrastructure.Common.Persistence;

namespace Grasp.Infrastructure.Modules.Preferences.Persistence;

internal sealed class UserPreferencesRepository : IUserPreferencesRepository
{
    private readonly DbSession _session;

    public UserPreferencesRepository(DbSession session)
    {
        _session = session;
    }

    public async Task<IReadOnlyList<string>> GetAppsOrderAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT apps_order
            FROM app.user_preferences
            WHERE user_id = @userId
            LIMIT 1
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var order = await connection.QuerySingleOrDefaultAsync<string[]?>(new CommandDefinition(
            sql,
            new { userId },
            _session.Transaction,
            cancellationToken: cancellationToken));

        return order ?? [];
    }

    public async Task SaveAppsOrderAsync(
        Guid userId,
        IReadOnlyList<string> appsOrder,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO app.user_preferences (user_id, apps_order, updated_at)
            VALUES (@userId, @appsOrder, @updatedAt)
            ON CONFLICT (user_id) DO UPDATE
            SET apps_order = EXCLUDED.apps_order,
                updated_at = EXCLUDED.updated_at
            """;

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            new { userId, appsOrder = appsOrder.ToArray(), updatedAt },
            _session.Transaction,
            cancellationToken: cancellationToken));
    }
}
