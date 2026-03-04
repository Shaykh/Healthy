using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents.Inventory;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

public sealed class InventoryItemUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InventoryItemUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InventoryItemUpdatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<InventoryItemUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "inventory.item.updated",
            typeof(ItemUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
