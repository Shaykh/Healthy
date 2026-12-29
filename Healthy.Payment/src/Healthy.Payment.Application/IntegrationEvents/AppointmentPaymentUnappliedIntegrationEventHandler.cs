using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Payment.Application.IntegrationEvents;

/// <summary>Paiement réussi que le rendez-vous n'a pas pu appliquer (D9) : remboursement intégral, une seule fois.</summary>
public sealed class AppointmentPaymentUnappliedIntegrationEventHandler(
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context,
    TimeProvider clock) : IIntegrationEventHandler<AppointmentPaymentUnappliedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentPaymentUnappliedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        using var scope = context.Use(EnvelopeEstablishment.Of(integrationEvent));
        await runner.RunAsync(integrationEvent.AppointmentId, async ct =>
        {
            var payment = await payments.GetAsync(integrationEvent.PaymentId, ct);
            if (payment is null || payment.AppointmentId != integrationEvent.AppointmentId)
                throw new PermanentIntegrationEventException($"Payment {integrationEvent.PaymentId} is unknown for this appointment.");
            if (payment.IsOpen)
                throw new InvalidOperationException($"Payment {payment.Id} is not yet recorded as succeeded.");

            if (payment.Status == PaymentStatus.Succeeded)
            {
                var now = clock.GetUtcNow().UtcDateTime;
                payment.MarkUnapplied(now);
                await RefundPolicy.RequestAutomaticAsync(refunds, payment, RefundCause.UnappliedPayment, now, ct);
            }

            return true;
        }, cancellationToken);
    }
}
