using System.Text.Json;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Inventory;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

public sealed class InventoryItemUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InventoryItemUpdatedEventHandler> logger)
    : IDomainEventHandler<InventoryItemUpdatedEvent>
{
    public async Task HandleAsync(InventoryItemUpdatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Inventory item updated: ItemId={ItemId}, ItemCode={ItemCode}", domainEvent.ItemId, domainEvent.ItemCode);

        var integrationEvent = new ItemUpdatedIntegrationEvent
        {
            ItemId = domainEvent.ItemId,
            ItemCode = domainEvent.ItemCode,
            Name = domainEvent.Name,
            Category = domainEvent.Category,
            Quantity = domainEvent.Quantity,
            Unit = domainEvent.Unit,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "inventory.item.updated",
            typeof(ItemUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
