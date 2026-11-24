using System.Text.Json;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Inventory;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

public sealed class InventoryItemCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InventoryItemCreatedEventHandler> logger)
    : IDomainEventHandler<InventoryItemCreatedEvent>
{
    public async Task HandleAsync(InventoryItemCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Inventory item created: ItemId={ItemId}, ItemCode={ItemCode}", domainEvent.ItemId, domainEvent.ItemCode);

        var integrationEvent = new ItemCreatedIntegrationEvent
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
            "inventory.item.created",
            typeof(ItemCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
