namespace Grasp.Application.Common.Abstractions;

/// <summary>
/// Маркер use case, который обязан выполняться в транзакции Unit of Work.
/// Нужен, чтобы TransactionBehavior не открывал транзакцию на чтения.
/// </summary>
public interface ITransactionalRequest
{
}
