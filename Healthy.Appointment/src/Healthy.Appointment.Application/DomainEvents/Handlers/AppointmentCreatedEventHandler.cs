using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>
/// Handler for AppointmentCreatedEvent domain event.
/// Publishes the event to RabbitMQ for inter-service communication.
/// </summary>
public sealed class AppointmentCreatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<AppointmentCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Appointment created: AppointmentId={AppointmentId}, PatientId={PatientId}, StaffId={StaffId}, StartTime={StartTime}",
            domainEvent.AppointmentId,
            domainEvent.PatientId.Value,
            domainEvent.StaffId.Value,
            domainEvent.AppointmentTime.StartTime);

        // Publish to RabbitMQ for other microservices
        try
        {
            var integrationEvent = new AppointmentCreatedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PatientId = domainEvent.PatientId.Value,
                StaffId = domainEvent.StaffId.Value,
                StartTime = domainEvent.AppointmentTime.StartTime,
                EndTime = domainEvent.AppointmentTime.EndTime,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                exchange: "healthy.exchange",
                routingKey: "appointment.created",
                cancellationToken);

            logger.LogInformation(
                "AppointmentCreatedEvent published to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to publish AppointmentCreatedEvent to RabbitMQ: AppointmentId={AppointmentId}",
                domainEvent.AppointmentId);
            // Note: In production, you might want to use an outbox pattern to ensure message delivery
            throw;
        }
    }
}
