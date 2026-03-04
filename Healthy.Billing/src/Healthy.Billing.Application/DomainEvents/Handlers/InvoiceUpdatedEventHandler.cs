using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Billing.Domain.Events;
using Healthy.Shared.IntegrationEvents.Billing;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.DomainEvents.Handlers;

public sealed class InvoiceUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InvoiceUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InvoiceUpdatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<InvoiceUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Invoice updated: InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}", domainEvent.InvoiceId, domainEvent.InvoiceNumber);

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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "billing.invoice.updated",
            typeof(InvoiceUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
