using Healthy.Notification.Domain.Repositories;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handles AppointmentRescheduledIntegrationEvent: creates a notification for the patient.
/// </summary>
public sealed class AppointmentRescheduledIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<AppointmentRescheduledIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentRescheduledIntegrationEvent>
{
    public async Task HandleAsync(AppointmentRescheduledIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentRescheduled: AppointmentId={AppointmentId}, PatientId={PatientId}; creating notification.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var newStart = integrationEvent.NewStartTime.ToString("g");
        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "Appointment rescheduled",
            $"Your appointment has been rescheduled. New time: {newStart}.",
            "AppointmentRescheduled",
            "Appointment",
            integrationEvent.AppointmentId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for rescheduled appointment: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for appointment {AppointmentId}; skipping (idempotent).", integrationEvent.AppointmentId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for appointment {integrationEvent.AppointmentId}");
    }
}
