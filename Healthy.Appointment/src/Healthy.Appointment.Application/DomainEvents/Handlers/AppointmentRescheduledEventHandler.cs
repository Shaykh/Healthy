using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentRescheduledEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentRescheduledEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentRescheduledEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentRescheduledEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentRescheduledEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment rescheduled: AppointmentId={AppointmentId}, OldStartTime={OldStartTime}, NewStartTime={NewStartTime}",
            domainEvent.AppointmentId,
            domainEvent.OldAppointmentTime.StartTime,
            domainEvent.NewAppointmentTime.StartTime);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentRescheduledIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId,
                OldStartTime = domainEvent.OldAppointmentTime.StartTime,
                OldEndTime = domainEvent.OldAppointmentTime.EndTime,
                NewStartTime = domainEvent.NewAppointmentTime.StartTime,
                NewEndTime = domainEvent.NewAppointmentTime.EndTime,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.rescheduled",
                cancellationToken);

            logger.LogInformation(
                "AppointmentRescheduledEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentRescheduledEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
