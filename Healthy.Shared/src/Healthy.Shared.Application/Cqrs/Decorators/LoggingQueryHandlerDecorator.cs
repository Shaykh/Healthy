using Healthy.Shared.Domain.Common;
using System.Diagnostics;
using Healthy.Shared.Application.Logging;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Application.Cqrs.Decorators;

/// <summary>
/// Décorateur de journalisation des requêtes : traces structurées de début, de fin et d'erreur
/// (RequestName, RequestId, CorrelationId lorsqu'il est disponible, ElapsedMilliseconds).
/// Gabarits, niveaux et propriétés identiques à l'ancien comportement de pipeline ; seule la catégorie de log change (D11).
/// </summary>
/// <typeparam name="TQuery">Type de la requête.</typeparam>
/// <typeparam name="TResult">Type du résultat.</typeparam>
public sealed class LoggingQueryHandlerDecorator<TQuery, TResult>(
    IQueryHandler<TQuery, TResult> inner,
    ILogger<LoggingQueryHandlerDecorator<TQuery, TResult>> logger,
    ICorrelationIdProvider correlationIdProvider) : IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : Result
{
    /// <inheritdoc />
    public async Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken)
    {
        var requestName = typeof(TQuery).Name;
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
            var response = await inner.HandleAsync(query, cancellationToken);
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
