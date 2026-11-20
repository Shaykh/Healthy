using Healthy.Notification.Domain.Repositories;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handles AppointmentCompletedIntegrationEvent: creates a notification for the patient.
/// </summary>
public sealed class AppointmentCompletedIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<AppointmentCompletedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentCompletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentCompleted: AppointmentId={AppointmentId}, PatientId={PatientId}; creating notification.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "Appointment completed",
            "Your appointment has been completed. You may receive a follow-up invoice.",
            "AppointmentCompleted",
            "Appointment",
            integrationEvent.AppointmentId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for completed appointment: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for appointment {AppointmentId}; skipping (idempotent).", integrationEvent.AppointmentId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for appointment {integrationEvent.AppointmentId}");
    }
}
