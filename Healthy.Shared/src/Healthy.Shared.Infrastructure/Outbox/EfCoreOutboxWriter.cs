using System.Diagnostics;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Writes outbox messages to the same DbContext as the business data so they commit in one transaction.
/// Captures current trace context so the outbox processor can continue the same trace when publishing.
/// L'exchange est lu dans <c>RabbitMQ:ExchangeName</c> (défaut <c>healthy.exchange</c>), comme le publisher et le consommateur.
/// </summary>
public sealed class EfCoreOutboxWriter(IHasOutbox context, IConfiguration configuration) : IOutboxWriter
{
    private readonly string _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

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
