using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Payment.Application.IntegrationEvents;

/// <summary>
/// Confirmation d'un rendez-vous payé en ligne : date l'application du paiement, sans laquelle la supervision signale un succès non appliqué. Les réservations sur place sont
/// ignorées. Une confirmation en ligne suit toujours un paiement réussi : sans lui, l'échec renvoie le message en reprise puis en file morte.
/// </summary>
public sealed class AppointmentBookedIntegrationEventHandler(
    IPaymentRepository payments,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context,
    TimeProvider clock) : IIntegrationEventHandler<AppointmentBookedIntegrationEvent>
{
    private const string OnlinePaymentMode = "online";

    public async Task HandleAsync(AppointmentBookedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(integrationEvent.PaymentMode, OnlinePaymentMode, StringComparison.Ordinal))
            return;

        using var scope = context.Use(EnvelopeEstablishment.Of(integrationEvent));
        await runner.RunAsync(integrationEvent.AppointmentId, async ct =>
        {
            // Au plus un paiement réussi par rendez-vous (D8) ; remboursé entre-temps, il compte encore.
            var payment = (await payments.ListByAppointmentAsync(integrationEvent.AppointmentId, ct))
                .SingleOrDefault(p => p.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded)
                ?? throw new InvalidOperationException($"No succeeded payment is recorded for appointment {integrationEvent.AppointmentId}.");
            payment.MarkApplied(clock.GetUtcNow().UtcDateTime);
            return true;
        }, cancellationToken);
    }
}
