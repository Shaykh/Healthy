using Healthy.Shared.Application.Common;
using Healthy.Patient.Domain.Events;
using Healthy.Shared.IntegrationEvents.Patient;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for PatientCreatedEvent. Publishes integration event to RabbitMQ.
/// </summary>
public sealed class PatientCreatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<PatientCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<PatientCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<PatientCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Patient created: PatientId={PatientId}, PatientNumber event data",
            domainEvent.PatientId);

        try
        {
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

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "patient.created",
                cancellationToken);

            logger.LogInformation("PatientCreatedEvent published to RabbitMQ: PatientId={PatientId}", domainEvent.PatientId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish PatientCreatedEvent to RabbitMQ: PatientId={PatientId}", domainEvent.PatientId);
            throw;
        }
    }
}
