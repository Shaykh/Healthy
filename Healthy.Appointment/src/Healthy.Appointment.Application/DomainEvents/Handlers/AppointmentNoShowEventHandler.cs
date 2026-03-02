using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentNoShowEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentNoShowEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentNoShowEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentNoShowEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentNoShowEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment marked as no-show: AppointmentId={AppointmentId}",
            domainEvent.AppointmentId);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentNoShowIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.noshow",
                cancellationToken);

            logger.LogInformation(
                "AppointmentNoShowEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentNoShowEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
