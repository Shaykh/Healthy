using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents.Inventory;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

public sealed class InventoryItemCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InventoryItemCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InventoryItemCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<InventoryItemCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "inventory.item.created",
            typeof(ItemCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
