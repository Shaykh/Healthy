using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>AppointmentCreatedIntegrationEvent</c> : crée une notification pour le patient.
/// </summary>
public sealed class AppointmentCreatedIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<AppointmentCreatedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentCreatedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed AppointmentCreated: AppointmentId={AppointmentId}, PatientId={PatientId}; creating notification.",
            integrationEvent.AppointmentId,
            integrationEvent.PatientId);

        var startTime = integrationEvent.StartTime.ToString("g");
        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "Appointment scheduled",
            $"Your appointment has been scheduled for {startTime}.",
            "AppointmentCreated",
            "Appointment",
            integrationEvent.AppointmentId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for new appointment: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for appointment {AppointmentId}; skipping (idempotent).", integrationEvent.AppointmentId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for appointment {integrationEvent.AppointmentId}");
    }
}
