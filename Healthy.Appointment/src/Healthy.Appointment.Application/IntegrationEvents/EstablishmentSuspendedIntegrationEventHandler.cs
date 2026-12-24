using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>directory.establishment-suspended</c> (D10) dans <c>BookingSettings</c> de l'établissement : plus de créneau ni de réservation ; si <c>CancelUpcomingAppointments</c> est vrai,
/// les rendez-vous à venir de l'établissement sont annulés « par l'établissement » et leurs créneaux libérés. Idempotent ; un événement plus ancien est ignoré. L'établissement vient de l'enveloppe.
/// </summary>
public sealed class EstablishmentSuspendedIntegrationEventHandler(
    IEstablishmentContextAccessor accessor,
    IAgendaRepository repository,
    IUpcomingAppointmentsCanceller canceller,
    IAppointmentSystemAccess systemAccess,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<EstablishmentSuspendedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentSuspendedIntegrationEvent>
{
    public async Task HandleAsync(EstablishmentSuspendedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
        {
            logger.LogWarning("Establishment suspension event without establishment; ignored.");
            return;
        }

        using var system = systemAccess.Begin(AppointmentSystemReason.WaitlistSlotRelease);
        using (accessor.Use(establishmentId))
        {
            var settings = await repository.GetSettingsAsync(cancellationToken);
            if (settings is null)
            {
                settings = BookingSettings.Create(establishmentId, SlotCalculator.DefaultHorizonDays, SlotCalculator.DefaultMinimumNoticeHours, 0);
                await repository.AddSettingsAsync(settings, cancellationToken);
            }

            if (!settings.ApplySuspension(integrationEvent.Until, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Establishment {EstablishmentId} suspension event is older than the current state; ignored.", establishmentId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (integrationEvent.CancelUpcomingAppointments)
                await canceller.CancelAsync(null, cancellationToken);

            await recalculator.RecomputeEstablishmentAsync(cancellationToken);
        }
    }
}
