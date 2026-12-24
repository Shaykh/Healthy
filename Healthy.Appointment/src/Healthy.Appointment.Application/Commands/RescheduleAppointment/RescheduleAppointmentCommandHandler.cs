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
/// <c>appointment.rescheduled.v2</c> est écrit. Identifiant et code du rendez-vous inchangés.
/// </summary>
public sealed class RescheduleAppointmentCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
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
        using var system = systemAccess.Begin(AppointmentSystemReason.WaitlistSlotRelease);
        var appointment = await appointments.GetAsync(command.AppointmentId, cancellationToken);
        if (appointment is null)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        var allowed = user.PatientId is not null
            ? await guard.IsSelfOrGuardianAsync(appointment.PatientId, cancellationToken)
            : guard.IsActiveEstablishment(appointment.EstablishmentId);
        if (allowed.IsFailure)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        if (command.ProfessionalId != appointment.ProfessionalId || command.ActId != appointment.ActId)
            return Result.Failure<AppointmentResponse>(BookingErrors.InvalidSlot("The new slot must be of the same practitioner and the same act."));

        // V3 : le site doit appartenir à l'établissement du rendez-vous (un site d'un autre établissement est un créneau invalide, pas un refus de réservation).
        bool siteInEstablishment;
        using (accessor.Use(appointment.EstablishmentId, user.PatientId))
            siteInEstablishment = await agenda.GetSiteAsync(command.SiteId, cancellationToken) is not null;
        if (!siteInEstablishment)
            return Result.Failure<AppointmentResponse>(BookingErrors.InvalidSlot("The new slot must be on a site of the same establishment."));

        var target = await planner.ResolveAsync(command.ProfessionalId, command.SiteId, command.ActId, cancellationToken);
        if (target.IsFailure)
            return Result.Failure<AppointmentResponse>(target.Error);

        var now = clock.GetUtcNow().UtcDateTime;
        var planned = await planner.PlanAsync(target.Value, command.ProfessionalId, command.SiteId, AgendaFormats.ToUtc(command.Start), command.SlotId, (appointment.Start, appointment.End), cancellationToken);
        if (planned.IsFailure)
            return Result.Failure<AppointmentResponse>(planned.Error);

        var released = new ReleasedSlot(
            appointment.EstablishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.ActLabel, appointment.SiteName, appointment.Start, appointment.End, appointment.PatientId);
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
                await offers.OfferAsync(released, cancellationToken);
                try
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
                catch (OccupiedPeriodConflictException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.SlotUnavailable(await planner.ListAlternativesAsync(target.Value, command.ProfessionalId, command.SiteId, planned.Value.Start, (appointment.Start, appointment.End), cancellationToken)));
                }
                catch (PatientPeriodConflictException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.PatientOverlap());
                }
            }

            await recalculator.TryRecomputeAsync(appointment.ProfessionalId, cancellationToken);
        }

        logger.LogInformation("Appointment {AppointmentId} rescheduled", appointment.Id);
        return Result.Success(appointment.ToResponse());
    }
}
