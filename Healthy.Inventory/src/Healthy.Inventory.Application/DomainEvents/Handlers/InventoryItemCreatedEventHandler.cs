using Healthy.Shared.Application.Common;
using Healthy.Inventory.Domain.Events;
using Healthy.Shared.IntegrationEvents.Inventory;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Inventory.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for InventoryItemCreatedEvent. Publishes integration event to RabbitMQ.
/// </summary>
public sealed class InventoryItemCreatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<InventoryItemCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InventoryItemCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<InventoryItemCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Inventory item created: ItemId={ItemId}, ItemCode={ItemCode}",
            domainEvent.ItemId,
            domainEvent.ItemCode);

        try
        {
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

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "inventory.item.created",
                cancellationToken);

            logger.LogInformation("InventoryItemCreatedEvent published to RabbitMQ: ItemId={ItemId}", domainEvent.ItemId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish InventoryItemCreatedEvent to RabbitMQ: ItemId={ItemId}", domainEvent.ItemId);
            throw;
        }
    }
}
