using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Billing.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Billing;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Billing.Application.DomainEvents.Handlers;

public sealed class InvoiceUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<InvoiceUpdatedEventHandler> logger)
    : IDomainEventHandler<InvoiceUpdatedEvent>
{
    public async Task HandleAsync(InvoiceUpdatedEvent domainEvent, CancellationToken cancellationToken)
    {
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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "billing.invoice.updated",
            typeof(InvoiceUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
