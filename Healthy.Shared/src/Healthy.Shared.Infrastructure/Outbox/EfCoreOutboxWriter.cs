using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Writes outbox messages to the same DbContext as the business data so they commit in one transaction.
/// </summary>
public sealed class EfCoreOutboxWriter(IHasOutbox context) : IOutboxWriter
{
    public Task EnqueueAsync(string exchange, string routingKey, string eventTypeName, string payloadJson, CancellationToken cancellationToken = default)
    {
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Exchange = exchange,
            RoutingKey = routingKey,
            EventTypeName = eventTypeName,
            PayloadJson = payloadJson,
            CreatedAtUtc = DateTime.UtcNow
        };
        context.OutboxMessages.Add(message);
        return Task.CompletedTask;
    }
}
