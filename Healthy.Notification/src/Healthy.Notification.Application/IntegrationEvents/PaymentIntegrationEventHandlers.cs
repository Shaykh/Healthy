using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Payment;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary><c>payment.failed</c> : notification de l'application au responsable, sans SMS (D12). Idempotent.</summary>
public sealed class PaymentFailedIntegrationEventHandler(
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<PaymentFailedIntegrationEvent>
{
    public Task HandleAsync(PaymentFailedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        PaymentMessages.ScheduleAsync(
            scheduled, delivery, unitOfWork, NotificationKinds.PaymentFailed, integrationEvent.BookedByPatientId, integrationEvent.OccurredOn,
            integrationEvent.AppointmentId, integrationEvent.Code, null, cancellationToken);
}

/// <summary>
/// <c>appointment.expired</c> : notification de l'application au responsable, sans SMS (D12). L'état du rendez-vous n'est pas modifié : un paiement tardif peut encore le
/// confirmer (D9), avec sa confirmation et ses rappels. Idempotent.
/// </summary>
public sealed class AppointmentExpiredIntegrationEventHandler(
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<AppointmentExpiredIntegrationEvent>
{
    public Task HandleAsync(AppointmentExpiredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        PaymentMessages.ScheduleAsync(
            scheduled, delivery, unitOfWork, NotificationKinds.AppointmentExpired, integrationEvent.BookedByPatientId, integrationEvent.OccurredOn,
            integrationEvent.AppointmentId, integrationEvent.Code, null, cancellationToken);
}

/// <summary><c>payment.refunded</c> : SMS et notification de l'application au responsable, non désactivables, texte selon la cause (D12). Idempotent.</summary>
public sealed class PaymentRefundedIntegrationEventHandler(
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<PaymentRefundedIntegrationEvent>
{
    public Task HandleAsync(PaymentRefundedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var kind = integrationEvent.Cause switch
        {
            RefundCauses.Cancellation => NotificationKinds.RefundCancellation,
            RefundCauses.UnappliedPayment => NotificationKinds.RefundUnappliedPayment,
            RefundCauses.Manual => NotificationKinds.RefundManual,
            _ => throw new PermanentIntegrationEventException("payment.refunded carries an unknown cause.")
        };
        return PaymentMessages.ScheduleAsync(
            scheduled, delivery, unitOfWork, kind, integrationEvent.BookedByPatientId, integrationEvent.OccurredOn,
            integrationEvent.AppointmentId, integrationEvent.Code, integrationEvent.AmountXof, cancellationToken);
    }
}

/// <summary>
/// Planification et envoi immédiat d'un message de paiement, unique par <c>(rendez-vous, nature, instant de l'événement)</c>. Un contact purgé (compte supprimé) est
/// traité à l'envoi : l'envoi est abandonné, sans erreur ni reprise.
/// </summary>
internal static class PaymentMessages
{
    public static async Task ScheduleAsync(
        IScheduledNotificationRepository scheduled, INotificationDelivery delivery, IUnitOfWork unitOfWork, string kind, Guid recipientPatientId, DateTime occurredOn,
        Guid appointmentId, string code, int? amountXof, CancellationToken cancellationToken)
    {
        var occurredAt = EventTime.Truncate(occurredOn);
        var notification = await scheduled.FindAsync(appointmentId, kind, occurredAt, cancellationToken);
        if (notification is null)
        {
            notification = ScheduledNotification.CreateForPayment(kind, recipientPatientId, occurredAt, appointmentId, code, amountXof);
            await scheduled.AddAsync(notification, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await delivery.DispatchAsync(notification.Id, cancellationToken);
    }
}
