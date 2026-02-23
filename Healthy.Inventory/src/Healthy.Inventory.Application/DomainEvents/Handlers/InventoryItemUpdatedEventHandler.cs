using Healthy.Shared.Application.Common;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents.Inventory;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for InventoryItemUpdatedEvent. Publishes integration event to RabbitMQ.
/// </summary>
public sealed class InventoryItemUpdatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<InventoryItemUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InventoryItemUpdatedEvent>>
{
    public async Task Handle(DomainEventNotification<InventoryItemUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Inventory item updated: ItemId={ItemId}, ItemCode={ItemCode}",
            domainEvent.ItemId,
            domainEvent.ItemCode);

        try
        {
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

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "inventory.item.updated",
                cancellationToken);

            logger.LogInformation("InventoryItemUpdatedEvent published to RabbitMQ: ItemId={ItemId}", domainEvent.ItemId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish InventoryItemUpdatedEvent to RabbitMQ: ItemId={ItemId}", domainEvent.ItemId);
            throw;
        }
    }
}
