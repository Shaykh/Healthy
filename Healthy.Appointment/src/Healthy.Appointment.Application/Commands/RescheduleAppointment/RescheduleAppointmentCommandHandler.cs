using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>
/// Déplace un rendez-vous confirmé (RG-037, V3) : même praticien et même acte ; le site doit être de l'établissement du rendez-vous, sinon <c>400</c> <c>appointment.invalid_slot</c>. Le nouveau
/// créneau passe les mêmes contrôles que la réservation ; l'ancienne période est libérée (offerte à la liste d'attente) et la nouvelle occupée dans <b>une</b> transaction ;
/// <c>appointment.rescheduled.v2</c> est écrit. Identifiant et code du rendez-vous inchangés. Seul le patient (ou son responsable) déplace : tout autre appelant reçoit <c>404</c>.
/// </summary>
public sealed class RescheduleAppointmentCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IBookingEligibility eligibility,
    IBookingPlanner planner,
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IAppointmentSystemAccess systemAccess,
    IWaitlistOfferService offers,
    IPatientLock patientLock,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    TimeProvider clock,
    ILogger<RescheduleAppointmentCommandHandler> logger) : ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(RescheduleAppointmentCommand command, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        var appointment = await appointments.GetAsync(command.AppointmentId, cancellationToken);
        if (appointment is null)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        if ((await guard.IsSelfOrGuardianAsync(appointment.PatientId, cancellationToken)).IsFailure)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        // US-005 c1 : déplacer exige le consentement de l'appelant (après la portée, avant toute écriture) ; l'annulation reste toujours possible.
        var consent = await eligibility.CheckConsentAsync(caller, cancellationToken);
        if (consent.IsFailure)
            return Result.Failure<AppointmentResponse>(consent.Error);

        if (command.ProfessionalId != appointment.ProfessionalId || command.ActId != appointment.ActId)
            return Result.Failure<AppointmentResponse>(BookingErrors.InvalidSlot("The new slot must be of the same practitioner and the same act."));

        // V3 : le site doit appartenir à l'établissement du rendez-vous (un site d'un autre établissement est un créneau invalide, pas un refus de réservation).
        bool siteInEstablishment;
        using (accessor.Use(appointment.EstablishmentId, user.PatientId))
            siteInEstablishment = await agenda.GetSiteAsync(command.SiteId, cancellationToken) is not null;
        if (!siteInEstablishment)
            return Result.Failure<AppointmentResponse>(BookingErrors.InvalidSlot("The new slot must be on a site of the same establishment."));

        // RG-037 : le paiement en ligne déjà fait est reporté, quels que soient les modes proposés aujourd'hui.
        var target = appointment.PaymentMode == AppointmentPaymentMode.Online
            ? await planner.ResolvePrepaidAsync(command.ProfessionalId, command.SiteId, command.ActId, cancellationToken)
            : await planner.ResolveAsync(command.ProfessionalId, command.SiteId, command.ActId, cancellationToken);
        if (target.IsFailure)
            return Result.Failure<AppointmentResponse>(target.Error);

        var now = clock.GetUtcNow().UtcDateTime;
        var planned = await planner.PlanAsync(target.Value, command.ProfessionalId, command.SiteId, AgendaFormats.ToUtc(command.Start), command.SlotId, (appointment.Start, appointment.End), cancellationToken);
        if (planned.IsFailure)
            return Result.Failure<AppointmentResponse>(planned.Error);

        var released = new ReleasedSlot(
            appointment.EstablishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.ActLabel, appointment.SiteName, appointment.Start, appointment.End, appointment.PatientId)
        {
            PeriodStillHeld = true
        };
        // La portée système est ouverte avant le verrou du patient, qui garde la connexion ouverte : l'intercepteur lit la portée à l'ouverture.
        using var system = systemAccess.Begin(AppointmentSystemReason.WaitlistSlotRelease);
        using (accessor.Use(appointment.EstablishmentId, user.PatientId))
        {
            await using (await patientLock.AcquireAsync(appointment.PatientId, cancellationToken))
            {
                if (await appointments.HasActiveOverlapAsync(appointment.PatientId, planned.Value.Start, planned.Value.End, appointment.Id, cancellationToken))
                    return Result.Failure<AppointmentResponse>(BookingErrors.PatientOverlap());

                var moved = appointment.Reschedule(command.SiteId, target.Value.SiteName, planned.Value.Start, planned.Value.End, target.Value.FreeCancellationHours, now);
                if (moved.IsFailure)
                    return Result.Failure<AppointmentResponse>(moved.Error);

                if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is not { } slot)
                    return Result.Failure<AppointmentResponse>(BookingErrors.InvalidTransition("The appointment has no occupied period."));

                slot.MoveTo(command.SiteId, planned.Value.Start, planned.Value.End);
                await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
                appointment.ClearDomainEvents();
                // Un nouveau créneau qui recoupe l'ancien ne libère pas celui-ci : rien à offrir.
                if (!(planned.Value.Start < released.End && released.Start < planned.Value.End))
                    await offers.OfferAsync(released, cancellationToken);
                try
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
                catch (OccupiedPeriodConflictException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.SlotUnavailable(await planner.ListAlternativesAsync(target.Value, command.ProfessionalId, command.SiteId, planned.Value.Start, (released.Start, released.End), cancellationToken)));
                }
                catch (ConcurrentUpdateException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.InvalidTransition("The appointment was modified by another request."));
                }
                catch (PatientPeriodConflictException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.PatientOverlap());
                }
            }

            await recalculator.TryRecomputeAsync(appointment.ProfessionalId, cancellationToken);
        }

        logger.LogInformation("Appointment {AppointmentId} rescheduled", appointment.Id);
        return Result.Success(appointment.ToResponse(now));
    }
}
