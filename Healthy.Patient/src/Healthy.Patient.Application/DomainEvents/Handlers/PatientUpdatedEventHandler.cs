using Healthy.Shared.Application.Common;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.IntegrationEvents.Patient;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for PatientUpdatedEvent. Publishes integration event to RabbitMQ.
/// </summary>
public sealed class PatientUpdatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<PatientUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<PatientUpdatedEvent>>
{
    public async Task Handle(DomainEventNotification<PatientUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Patient updated: PatientId={PatientId}",
            domainEvent.PatientId);

        try
        {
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

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "patient.updated",
                cancellationToken);

            logger.LogInformation("PatientUpdatedEvent published to RabbitMQ: PatientId={PatientId}", domainEvent.PatientId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish PatientUpdatedEvent to RabbitMQ: PatientId={PatientId}", domainEvent.PatientId);
            throw;
        }
    }
}
