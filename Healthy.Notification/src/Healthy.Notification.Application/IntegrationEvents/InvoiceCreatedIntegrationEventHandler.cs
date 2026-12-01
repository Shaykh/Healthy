using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Billing;
using Microsoft.Extensions.Logging;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>InvoiceCreatedIntegrationEvent</c> : crée une notification pour le patient.
/// </summary>
public sealed class InvoiceCreatedIntegrationEventHandler(
    INotificationRepository repository,
    ILogger<InvoiceCreatedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<InvoiceCreatedIntegrationEvent>
{
    public async Task HandleAsync(InvoiceCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed InvoiceCreated: InvoiceId={InvoiceId}, PatientId={PatientId}; creating notification.",
            integrationEvent.InvoiceId,
            integrationEvent.PatientId);

        var notification = NotificationEntity.Create(
            integrationEvent.PatientId,
            "Patient",
            "New invoice",
            $"Invoice {integrationEvent.InvoiceNumber} has been created. Amount: {integrationEvent.Currency} {integrationEvent.Amount:N2}. Status: {integrationEvent.Status}.",
            "InvoiceCreated",
            "Billing",
            integrationEvent.InvoiceId,
            integrationEvent.OccurredOn,
            sourceEventId: integrationEvent.EventId);

        var result = await repository.AddAsync(notification, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Notification created for invoice: NotificationId={NotificationId}", notification.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Notification already exists for invoice {InvoiceId}; skipping (idempotent).", integrationEvent.InvoiceId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create notification for invoice {integrationEvent.InvoiceId}");
    }
}
