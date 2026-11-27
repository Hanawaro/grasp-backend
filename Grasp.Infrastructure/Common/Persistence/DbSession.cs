using System.Data;
using Npgsql;

namespace Grasp.Infrastructure.Common.Persistence;

/// <summary>
/// Одно соединение Npgsql на scope (HTTP-запрос / use case). Репозитории берут
/// соединение отсюда, Unit of Work выставляет транзакцию — так все SQL-вызовы
/// внутри use case автоматически попадают в одну транзакцию.
/// </summary>
public sealed class DbSession : IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private NpgsqlConnection? _connection;

    public DbSession(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public NpgsqlTransaction? Transaction { get; private set; }

    public async Task<NpgsqlConnection> GetOpenConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is null)
        {
            _connection = _dataSource.CreateConnection();
        }

        if (_connection.State != ConnectionState.Open)
        {
            await _connection.OpenAsync(cancellationToken);
        }

        return _connection;
    }

    public void SetTransaction(NpgsqlTransaction? transaction) => Transaction = transaction;

    public async ValueTask DisposeAsync()
    {
        if (Transaction is not null)
        {
            await Transaction.DisposeAsync();
            Transaction = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
