using System.Diagnostics;
using Healthy.Shared.Application.Logging;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior for logging requests and responses with structured fields
/// (RequestName, RequestId, CorrelationId when available, ElapsedMilliseconds).
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger,
    ICorrelationIdProvider correlationIdProvider) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var requestId = Guid.NewGuid().ToString("N");
        var correlationId = correlationIdProvider.GetCorrelationId();

        logger.LogInformation(
            $"[START] {{{LogPropertyNames.RequestName}}} {{{LogPropertyNames.RequestId}}} {{{LogPropertyNames.CorrelationId}}}",
            requestName,
            requestId,
            correlationId);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken);
            stopwatch.Stop();

            logger.LogInformation(
                $"[END] {{{LogPropertyNames.RequestName}}} {{{LogPropertyNames.RequestId}}} {{{LogPropertyNames.CorrelationId}}} Completed in {{{LogPropertyNames.ElapsedMilliseconds}}}ms",
                requestName,
                requestId,
                correlationId,
                stopwatch.ElapsedMilliseconds);

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(
                ex,
                $"[ERROR] {{{LogPropertyNames.RequestName}}} {{{LogPropertyNames.RequestId}}} {{{LogPropertyNames.CorrelationId}}} Failed after {{{LogPropertyNames.ElapsedMilliseconds}}}ms",
                requestName,
                requestId,
                correlationId,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}
