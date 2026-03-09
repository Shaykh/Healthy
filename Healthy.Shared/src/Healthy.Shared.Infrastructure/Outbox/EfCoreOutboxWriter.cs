using System.Diagnostics;
using Healthy.Shared.Application.Common;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Writes outbox messages to the same DbContext as the business data so they commit in one transaction.
/// Captures current trace context so the outbox processor can continue the same trace when publishing.
/// </summary>
public sealed class EfCoreOutboxWriter(IHasOutbox context) : IOutboxWriter
{
    public Task EnqueueAsync(string exchange, string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default)
    {
        var activity = Activity.Current;
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Exchange = exchange,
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
