using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-suspended</c> (RG-015) dans <c>professional_states</c> (table transverse : l'événement n'a pas d'établissement) : un praticien suspendu ne reçoit plus
/// de plage et ne produit plus de créneau public, et, si <c>CancelUpcomingAppointments</c> est vrai, ses rendez-vous à venir sont annulés (D10, RG-015). Idempotent ; un événement plus ancien que le dernier appliqué est ignoré.
/// </summary>
public sealed class ProfessionalSuspendedIntegrationEventHandler(
    IAgendaRepository repository,
    IAppointmentRepository appointments,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    IEstablishmentContextAccessor accessor,
    IAppointmentSystemAccess systemAccess,
    IUpcomingAppointmentsCanceller canceller,
    TimeProvider clock,
    ILogger<ProfessionalSuspendedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalSuspendedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await repository.GetProfessionalStateAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (state is null)
        {
            state = ProfessionalState.Create(integrationEvent.ProfessionalId);
            state.ApplySuspension(integrationEvent.Until, integrationEvent.OccurredOn);
            await repository.AddProfessionalStateAsync(state, cancellationToken);
        }
        else if (!state.ApplySuspension(integrationEvent.Until, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} suspension event is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.RecomputeEverywhereAsync(integrationEvent.ProfessionalId, cancellationToken);

        // D10 : un praticien suspendu ne reçoit plus personne ; ses rendez-vous à venir sont annulés « par l'établissement », dans chacun de ses établissements.
        if (!integrationEvent.CancelUpcomingAppointments || !state.IsSuspendedAt(clock.GetUtcNow().UtcDateTime))
            return;

        // Les établissements sont retrouvés par les rendez-vous eux-mêmes (portée système, motif dédié), pas par la vue des plages : une plage supprimée n'épargne pas un rendez-vous.
        var now = clock.GetUtcNow().UtcDateTime;
        IReadOnlyList<Guid> establishments;
        using (systemAccess.Begin(AppointmentSystemReason.ProfessionalSuspension))
        {
            establishments = await appointments.ListEstablishmentsWithUpcomingActiveAsync(integrationEvent.ProfessionalId, now, cancellationToken);
        }

        // Un praticien suspendu n'est plus réservable : les créneaux libérés ne sont pas offerts à la liste d'attente.
        foreach (var establishmentId in establishments)
        {
            using (accessor.Use(establishmentId))
            {
                await canceller.CancelAsync(integrationEvent.ProfessionalId, cancellationToken);
            }
        }
    }
}
