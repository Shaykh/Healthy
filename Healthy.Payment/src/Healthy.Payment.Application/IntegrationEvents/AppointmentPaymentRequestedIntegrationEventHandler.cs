using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Payment.Application.IntegrationEvents;

/// <summary>Contexte d'établissement d'un événement consommé : celui de l'enveloppe.</summary>
internal static class EnvelopeEstablishment
{
    public static Guid Of(IntegrationEvent integrationEvent) =>
        integrationEvent.EstablishmentId
        ?? throw new PermanentIntegrationEventException($"Event {integrationEvent.EventId} has no establishment in its envelope.");
}

/// <summary>Projette le rendez-vous à payer (D3) ; une annulation déjà reçue le reste.</summary>
public sealed class AppointmentPaymentRequestedIntegrationEventHandler(
    IPayableAppointmentRepository appointments,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context) : IIntegrationEventHandler<AppointmentPaymentRequestedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentPaymentRequestedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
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

            appointment.RequestPayment(integrationEvent.AmountXof, integrationEvent.ExpiresAt);
            return true;
        }, cancellationToken);
    }
}
