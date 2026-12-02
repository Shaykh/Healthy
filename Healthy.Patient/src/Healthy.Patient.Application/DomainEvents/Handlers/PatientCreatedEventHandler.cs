using System.Text.Json;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.DomainEvents.Handlers;

/// <summary>
/// Handler de <c>PatientCreatedEvent</c>. Écrit l'événement d'intégration dans l'outbox transactionnelle (même transaction que le patient).
/// </summary>
public sealed class PatientCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<PatientCreatedEventHandler> logger)
    : IDomainEventHandler<PatientCreatedEvent>
{
    public async Task HandleAsync(PatientCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Patient created: PatientId={PatientId}", domainEvent.PatientId);

        var integrationEvent = new PatientCreatedIntegrationEvent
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
            "patient.created",
            typeof(PatientCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
