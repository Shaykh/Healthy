using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>PatientCreatedIntegrationEvent</c> : crée une notification pour le patient (la cible).
/// </summary>
public sealed class PatientCreatedIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<PatientCreatedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
{
    public async Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed PatientCreated: PatientId={PatientId}; creating notification.",
            integrationEvent.PatientId);

        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "Welcome",
            $"Welcome, {integrationEvent.FirstName} {integrationEvent.LastName}. Your account has been created.",
            "PatientCreated",
            "Patient",
            integrationEvent.PatientId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for patient: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for patient {PatientId}; skipping (idempotent).", integrationEvent.PatientId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for patient {integrationEvent.PatientId}");
    }
}
