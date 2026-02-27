using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentCompletedEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentCompletedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentCompletedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCompletedEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentCompletedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment completed: AppointmentId={AppointmentId}, PatientId={PatientId}",
            domainEvent.AppointmentId,
            domainEvent.PatientId);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentCompletedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.completed",
                cancellationToken);

            logger.LogInformation(
                "AppointmentCompletedEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentCompletedEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
