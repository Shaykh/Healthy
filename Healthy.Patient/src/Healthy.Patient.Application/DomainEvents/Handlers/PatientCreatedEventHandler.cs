using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.IntegrationEvents.Patient;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for PatientCreatedEvent. Writes integration event to the transactional outbox (same transaction as patient).
/// </summary>
public sealed class PatientCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<PatientCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<PatientCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<PatientCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "patient.created",
            typeof(PatientCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
