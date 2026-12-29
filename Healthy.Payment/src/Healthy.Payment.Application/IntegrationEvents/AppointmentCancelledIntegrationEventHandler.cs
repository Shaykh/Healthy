using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Payment.Application.IntegrationEvents;

/// <summary>
/// Annulation d'un rendez-vous (D10) : il n'est plus payable, et le reste dû d'un paiement réussi est remboursé si <c>RefundEligible</c>. Reçue avant le succès, elle fait
/// rembourser celui-ci à son arrivée.
/// </summary>
public sealed class AppointmentCancelledIntegrationEventHandler(
    IPayableAppointmentRepository appointments,
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context,
    TimeProvider clock) : IIntegrationEventHandler<AppointmentCancelledV2IntegrationEvent>
{
    public async Task HandleAsync(AppointmentCancelledV2IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var establishment = EnvelopeEstablishment.Of(integrationEvent);
        using var scope = context.Use(establishment);
        await runner.RunAsync(integrationEvent.AppointmentId, async ct =>
        {
            var appointment = await appointments.GetAsync(integrationEvent.AppointmentId, ct);
            if (appointment is null)
            {
                appointment = PayableAppointment.Create(
                    integrationEvent.AppointmentId, establishment, integrationEvent.Code, integrationEvent.PatientId, integrationEvent.BookedByPatientId);
                appointments.Add(appointment);
            }

            var now = clock.GetUtcNow().UtcDateTime;
            appointment.Cancel(now);
            if (!integrationEvent.RefundEligible)
                return true;

            foreach (var payment in await payments.ListByAppointmentAsync(integrationEvent.AppointmentId, ct))
            {
                if (payment.Status == PaymentStatus.Succeeded)
                    await RefundPolicy.RequestAutomaticAsync(refunds, payment, RefundCause.Cancellation, now, ct);
            }

            return true;
        }, cancellationToken);
    }
}
