using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>AppointmentConfirmedIntegrationEvent</c> : crée une notification pour le patient.
/// </summary>
public sealed class AppointmentConfirmedIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<AppointmentConfirmedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentConfirmedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentConfirmedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentConfirmed: AppointmentId={AppointmentId}, PatientId={PatientId}; creating notification.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "Appointment confirmed",
            "Your appointment has been confirmed.",
            "AppointmentConfirmed",
            "Appointment",
            integrationEvent.AppointmentId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for confirmed appointment: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for appointment {AppointmentId}; skipping (idempotent).", integrationEvent.AppointmentId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for appointment {integrationEvent.AppointmentId}");
    }
}
