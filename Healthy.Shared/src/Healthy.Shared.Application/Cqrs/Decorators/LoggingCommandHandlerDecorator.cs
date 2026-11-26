using System.Diagnostics;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Application.Cqrs.Decorators;

/// <summary>
/// Décorateur de journalisation des commandes : traces structurées de début, de fin et d'erreur
/// (RequestName, RequestId, CorrelationId lorsqu'il est disponible, ElapsedMilliseconds).
/// Gabarits, niveaux et propriétés identiques à l'ancien comportement de pipeline ; seule la catégorie de log change (D11).
/// </summary>
/// <typeparam name="TCommand">Type de la commande.</typeparam>
/// <typeparam name="TResult">Type du résultat.</typeparam>
public sealed class LoggingCommandHandlerDecorator<TCommand, TResult>(
    ICommandHandler<TCommand, TResult> inner,
    ILogger<LoggingCommandHandlerDecorator<TCommand, TResult>> logger,
    ICorrelationIdProvider correlationIdProvider) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : Result
{
    /// <inheritdoc />
    public async Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var requestName = typeof(TCommand).Name;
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
            var response = await inner.HandleAsync(command, cancellationToken);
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
