using System.Diagnostics;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Écrit les messages d'outbox dans le même DbContext que les données métier, pour qu'ils soient validés dans une seule transaction.
/// Capture le contexte de trace courant afin que le processeur d'outbox poursuive la même trace lors de la publication.
/// L'exchange est lu dans <c>RabbitMQ:ExchangeName</c> (défaut <c>healthy.exchange</c>), comme le producteur de messages et le consommateur.
/// </summary>
public sealed class EfCoreOutboxWriter(IHasOutbox context, IConfiguration configuration) : IOutboxWriter
{
    private readonly string _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

    /// <summary>
    /// Ajoute une ligne d'outbox au DbContext, sans l'enregistrer, avec l'exchange configuré et le contexte de trace courant ; elle est persistée par le prochain <c>SaveChanges</c>.
    /// </summary>
    public Task EnqueueAsync(string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current;
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Exchange = _exchangeName,
            RoutingKey = routingKey,
            EventTypeName = eventTypeName,
            PayloadJson = payloadJson,
            CreatedAtUtc = DateTime.UtcNow,
            TraceParent = activity?.Id,
            TraceState = activity?.TraceStateString
        };
        context.OutboxMessages.Add(message);
        return Task.CompletedTask;
    }
}
