using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Patient.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for PatientUpdatedEvent. Writes integration event to the transactional outbox (same transaction as patient).
/// </summary>
public sealed class PatientUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<PatientUpdatedEventHandler> logger)
    : IDomainEventHandler<PatientUpdatedEvent>
{
    public async Task HandleAsync(PatientUpdatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Patient updated: PatientId={PatientId}", domainEvent.PatientId);

        var integrationEvent = new PatientUpdatedIntegrationEvent
        {
            PatientId = domainEvent.PatientId,
            FirstName = domainEvent.FirstName,
            LastName = domainEvent.LastName,
            DateOfBirth = domainEvent.DateOfBirth,
            Email = domainEvent.Email,
            PhoneNumber = domainEvent.PhoneNumber,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "patient.updated",
            typeof(PatientUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
