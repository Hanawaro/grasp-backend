using Grasp.Application.Common.Abstractions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Grasp.Application.Common.Behaviors;

/// <summary>
/// Одна транзакция Npgsql на use case. Коммит выполняется для любого корректно
/// завершённого handler'а, включая Result.Failure: аудит неудачного входа и
/// инкремент lockout обязаны сохраниться. Rollback — только при исключении.
/// </summary>
public sealed class TransactionBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, ITransactionalRequest
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TransactionBehavior<TRequest, TResponse>> _logger;

    public TransactionBehavior(IUnitOfWork unitOfWork, ILogger<TransactionBehavior<TRequest, TResponse>> logger)
    {
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (_unitOfWork.HasActiveTransaction)
        {
            return await next();
        }

        await _unitOfWork.BeginAsync(cancellationToken);

        try
        {
            var response = await next();
            await _unitOfWork.CommitAsync(CancellationToken.None);
            return response;
        }
        catch
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
