using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>patient.account-deleted</c> (REV-16-009, décision de l'utilisateur du 24/12/2026) : les inscriptions à la liste d'attente du compte sont closes et ses offres ouvertes prennent fin
/// (la tâche périodique les fait passer au suivant) ; ses rendez-vous à venir sont annulés « par le patient », leurs périodes libérées et offertes à la liste d'attente comme pour une annulation
/// ordinaire ; le motif d'annulation est effacé sur tous ses rendez-vous. Rejouable : un second passage ne trouve plus rien à annuler. Le même traitement s'applique à chaque proche anonymisé avec le
/// compte, faute d'autre responsable (<c>AnonymisedDependentIds</c>) ; les consentements et profils projetés pour la réservation sont effacés ; un proche qui garde un autre responsable n'est pas touché, y compris pour les rendez-vous réservés par le compte supprimé.
/// </summary>
public sealed class PatientAccountDeletedIntegrationEventHandler(
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IWaitlistRepository waitlist,
    IWaitlistOfferService offers,
    IAppointmentSystemAccess systemAccess,
    BookingProfileProjection eligibility,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    TimeProvider clock,
    ILogger<PatientAccountDeletedIntegrationEventHandler> logger) : IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>
{
    public async Task HandleAsync(PatientAccountDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var accountId = integrationEvent.PatientId;
        Guid[] patientIds = [accountId, .. integrationEvent.AnonymisedDependentIds.Where(id => id != accountId).Distinct()];
        var now = clock.GetUtcNow().UtcDateTime;
        using var system = systemAccess.Begin(AppointmentSystemReason.AccountDeletion);

        // Consentements et profils projetés : effacés (pierre tombale), y compris pour les proches anonymisés.
        foreach (var patientId in patientIds)
            await eligibility.EraseAsync(patientId, now, cancellationToken);

        // D'abord la liste d'attente de TOUTES les personnes concernées : aucune ne doit être candidate aux créneaux que libèrent les annulations des autres.
        foreach (var patientId in patientIds)
        {
            foreach (var entry in await waitlist.ListStoredActiveEntriesAsync(patientId, cancellationToken))
                entry.Remove();
            foreach (var offer in await waitlist.ListOpenOffersOfPatientAsync(patientId, cancellationToken))
                offer.EndAt(now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var cancelled = 0;
        foreach (var patientId in patientIds)
            cancelled += await CancelAppointmentsAsync(patientId, now, cancellationToken);

        logger.LogInformation("Deleted patient account {PatientId}: {Count} upcoming appointments cancelled ({Dependents} anonymised dependents)", accountId, cancelled, patientIds.Length - 1);
    }

    /// <summary>Annule les rendez-vous à venir d'une personne supprimée et efface les motifs d'annulation de tous ses rendez-vous.</summary>
    private async Task<int> CancelAppointmentsAsync(Guid patientId, DateTime now, CancellationToken cancellationToken)
    {
        var cancelled = 0;
        foreach (var establishmentId in await appointments.ListEstablishmentsOfPatientAsync(patientId, cancellationToken))
        {
            using (accessor.Use(establishmentId))
            {
                var professionals = new HashSet<Guid>();
                foreach (var appointment in await appointments.ListOfPatientAsync(patientId, establishmentId, cancellationToken))
                {
                    appointment.EraseCancellationReason();
                    if (!appointment.IsActive || appointment.Start <= now || appointment.Cancel(AppointmentCancelledBy.Patient, null, now).IsFailure)
                        continue;

                    if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } slot)
                        agenda.RemoveOccupied(slot);

                    await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
                    appointment.ClearDomainEvents();
                    await offers.OfferAsync(
                        new ReleasedSlot(establishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.ActLabel, appointment.SiteName, appointment.Start, appointment.End, patientId)
                        {
                            PeriodStillHeld = true
                        },
                        cancellationToken);
                    // Un enregistrement par annulation : un événement rejoué reprend là où le traitement s'est arrêté.
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    professionals.Add(appointment.ProfessionalId);
                    cancelled++;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
                foreach (var professionalId in professionals)
                    await recalculator.TryRecomputeAsync(professionalId, cancellationToken);
            }
        }

        return cancelled;
    }
}
