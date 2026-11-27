using System.Diagnostics;
using Grasp.Application.Common.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Grasp.Application.Common.Behaviors;

/// <summary>
/// Логирует имя use case и длительность. Тело запроса и параметры не логируются:
/// в auth-сценариях там пароли и токены.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next();
            stopwatch.Stop();

            if (response is Common.Result { IsFailure: true } failed)
            {
                _logger.LogWarning(
                    "Use case {UseCase} completed with error {ErrorCode} in {ElapsedMilliseconds} ms",
                    requestName,
                    failed.Error.Code,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogInformation(
                    "Use case {UseCase} completed in {ElapsedMilliseconds} ms",
                    requestName,
                    stopwatch.ElapsedMilliseconds);
            }

            return response;
        }
        catch (RequestValidationException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(
                "Use case {UseCase} rejected by validation in {ElapsedMilliseconds} ms: {FieldCount} field(s)",
                requestName,
                stopwatch.ElapsedMilliseconds,
                ex.Errors.Count);
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Use case {UseCase} cancelled after {ElapsedMilliseconds} ms", requestName, stopwatch.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(
                ex,
                "Use case {UseCase} failed in {ElapsedMilliseconds} ms",
                requestName,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}
