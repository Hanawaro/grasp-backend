using System.Data;
using Grasp.Application.Common.Abstractions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Grasp.Infrastructure.Common.Persistence;

public sealed class NpgsqlUnitOfWork : IUnitOfWork, IAsyncDisposable
{
    private readonly DbSession _session;
    private readonly ILogger<NpgsqlUnitOfWork> _logger;

    public NpgsqlUnitOfWork(DbSession session, ILogger<NpgsqlUnitOfWork> logger)
    {
        _session = session;
        _logger = logger;
    }

    public bool HasActiveTransaction => _session.Transaction is not null;

    public async Task BeginAsync(CancellationToken cancellationToken)
    {
        if (HasActiveTransaction)
        {
            return;
        }

        var connection = await _session.GetOpenConnectionAsync(cancellationToken);
        var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        _session.SetTransaction((NpgsqlTransaction)transaction);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        var transaction = _session.Transaction;
        if (transaction is null)
        {
            return;
        }

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await transaction.DisposeAsync();
            _session.SetTransaction(null);
        }
    }

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        var transaction = _session.Transaction;
        if (transaction is null)
        {
            return;
        }

        try
        {
            await transaction.RollbackAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Rollback of the database transaction failed");
        }
        finally
        {
            await transaction.DisposeAsync();
            _session.SetTransaction(null);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (HasActiveTransaction)
        {
            await RollbackAsync(CancellationToken.None);
        }
    }
}
