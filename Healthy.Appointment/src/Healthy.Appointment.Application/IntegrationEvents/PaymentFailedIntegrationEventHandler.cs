using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>payment.failed</c> (RG-062) : le rendez-vous reste en attente et le créneau retenu, pour un nouvel essai, jusqu'à l'échéance traitée par la tâche d'expiration. Aucune écriture.
/// </summary>
public sealed class PaymentFailedIntegrationEventHandler(ILogger<PaymentFailedIntegrationEventHandler> logger) : IIntegrationEventHandler<PaymentFailedIntegrationEvent>
{
    public Task HandleAsync(PaymentFailedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Payment {PaymentId} failed for appointment {AppointmentId} ({ReasonCode}); the hold is kept",
            integrationEvent.PaymentId, integrationEvent.AppointmentId, integrationEvent.ReasonCode);
        return Task.CompletedTask;
    }
}
