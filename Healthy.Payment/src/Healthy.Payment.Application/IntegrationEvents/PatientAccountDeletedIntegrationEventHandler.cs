using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Payment.Application.IntegrationEvents;

/// <summary>
/// Suppression d'un compte (D13) : numéro masqué et page de paiement effacés, projections du compte et des proches anonymisés supprimées ; les transactions sont conservées.
/// </summary>
public sealed class PatientAccountDeletedIntegrationEventHandler(
    IPaymentRepository payments,
    IPayableAppointmentRepository appointments,
    IGuardianshipDirectory guardianships,
    IPaymentTransactionRunner runner,
    IPaymentSystemAccess systemAccess,
    IEstablishmentContextAccessor context,
    TimeProvider clock,
    ILogger<PatientAccountDeletedIntegrationEventHandler> logger) : IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>
{
    public async Task HandleAsync(PatientAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        Guid[] patientIds = [integrationEvent.PatientId, .. integrationEvent.AnonymisedDependentIds.Where(id => id != integrationEvent.PatientId).Distinct()];
        var anonymised = 0;
        foreach (var patientId in patientIds)
        {
            IReadOnlyList<PaymentKey> keys;
            IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)> projected;
            using (systemAccess.Begin(PaymentSystemReason.AccountDeletion))
            {
                keys = await payments.ListByPayerAsync(patientId, cancellationToken);
                projected = await appointments.ListByPatientAsync(patientId, cancellationToken);
            }

            foreach (var key in keys)
            {
                using var scope = context.Use(key.EstablishmentId);
                await runner.RunAsync(key.AppointmentId, async ct =>
                {
                    (await payments.GetAsync(key.PaymentId, ct))?.Anonymise();
                    return true;
                }, cancellationToken);
                anonymised++;
            }

            foreach (var (appointmentId, establishmentId) in projected)
            {
                using var scope = context.Use(establishmentId);
                await runner.RunAsync(appointmentId, async ct =>
                {
                    // Une transaction ouverte garde sa ligne : son résultat doit encore pouvoir être rapproché d'une annulation.
                    var open = (await payments.ListByAppointmentAsync(appointmentId, ct)).Any(p => p.IsOpen);
                    if (!open && await appointments.GetAsync(appointmentId, ct) is { } appointment)
                        appointments.Remove(appointment);
                    return true;
                }, cancellationToken);
            }

            await guardianships.RemoveForPatientAsync(patientId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        }

        logger.LogInformation("Deleted patient account {PatientId}: {Count} payments stripped of direct data.", integrationEvent.PatientId, anonymised);
    }
}
