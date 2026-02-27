using Healthy.Shared.Application.Common;
using Healthy.Billing.Domain.Events;
using Healthy.Shared.IntegrationEvents.Billing;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.DomainEvents.Handlers;

public sealed class InvoiceUpdatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<InvoiceUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InvoiceUpdatedEvent>>
{
    public async Task Handle(DomainEventNotification<InvoiceUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Invoice updated: InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}",
            domainEvent.InvoiceId,
            domainEvent.InvoiceNumber);

        try
        {
            var integrationEvent = new InvoiceUpdatedIntegrationEvent
            {
                InvoiceId = domainEvent.InvoiceId,
                PatientId = domainEvent.PatientId,
                InvoiceNumber = domainEvent.InvoiceNumber,
                Status = domainEvent.Status.ToString(),
                Amount = domainEvent.Amount,
                Currency = domainEvent.Currency,
                IssueDate = domainEvent.IssueDate,
                DueDate = domainEvent.DueDate,
                Description = domainEvent.Description,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "billing.invoice.updated",
                cancellationToken);

            logger.LogInformation("InvoiceUpdatedEvent published to RabbitMQ: InvoiceId={InvoiceId}", domainEvent.InvoiceId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish InvoiceUpdatedEvent to RabbitMQ: InvoiceId={InvoiceId}", domainEvent.InvoiceId);
            throw;
        }
    }
}
