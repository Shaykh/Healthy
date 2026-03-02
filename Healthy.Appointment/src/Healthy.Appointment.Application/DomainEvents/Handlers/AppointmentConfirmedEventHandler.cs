using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentConfirmedEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentConfirmedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentConfirmedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentConfirmedEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentConfirmedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment confirmed: AppointmentId={AppointmentId}",
            domainEvent.AppointmentId);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentConfirmedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.confirmed",
                cancellationToken);

            logger.LogInformation(
                "AppointmentConfirmedEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentConfirmedEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
