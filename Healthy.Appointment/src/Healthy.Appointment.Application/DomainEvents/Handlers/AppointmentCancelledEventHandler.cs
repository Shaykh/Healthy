using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentCancelledEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentCancelledEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentCancelledEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCancelledEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentCancelledEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment cancelled: AppointmentId={AppointmentId}, PatientId={PatientId}, Reason={Reason}",
            domainEvent.AppointmentId,
            domainEvent.PatientId,
            domainEvent.Reason);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentCancelledIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId,
                Reason = domainEvent.Reason,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.cancelled",
                cancellationToken);

            logger.LogInformation(
                "AppointmentCancelledEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentCancelledEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
