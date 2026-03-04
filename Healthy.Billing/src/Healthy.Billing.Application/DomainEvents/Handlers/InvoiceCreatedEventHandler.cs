using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Billing.Domain.Events;
using Healthy.Shared.IntegrationEvents.Billing;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Billing.Application.DomainEvents.Handlers;

public sealed class InvoiceCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InvoiceCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<InvoiceCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<InvoiceCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Invoice created: InvoiceId={InvoiceId}, InvoiceNumber={InvoiceNumber}", domainEvent.InvoiceId, domainEvent.InvoiceNumber);

        var integrationEvent = new InvoiceCreatedIntegrationEvent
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
            "billing.invoice.created",
            typeof(InvoiceCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
