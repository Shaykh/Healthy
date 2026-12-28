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

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>
/// Annule un rendez-vous (RG-041, D6). Le patient (ou son responsable) annule « par le patient », un professionnel de l'établissement actif « par l'établissement » ; une ressource hors portée
/// donne <c>404</c>. La période occupée est supprimée, l'événement <c>appointment.cancelled.v2</c> est écrit et le créneau libéré est offert à la liste d'attente (portée système, ouverte après
/// le contrôle des droits), dans une transaction. Une modification concurrente du rendez-vous donne <c>409</c> <c>appointment.invalid_transition</c>.
/// Le motif est enregistré avec le rendez-vous et n'apparaît ni dans l'événement ni dans un journal.
/// </summary>
public sealed class CancelAppointmentCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IAppointmentSystemAccess systemAccess,
    IWaitlistOfferService offers,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    TimeProvider clock,
    ILogger<CancelAppointmentCommandHandler> logger) : ICommandHandler<CancelAppointmentCommand, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(CancelAppointmentCommand command, CancellationToken cancellationToken)
    {
        var appointment = await appointments.GetAsync(command.AppointmentId, cancellationToken);
        if (appointment is null)
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));

        var cancelledBy = AppointmentCancelledBy.Establishment;
        if (user.PatientId is not null)
        {
            if ((await guard.IsSelfOrGuardianAsync(appointment.PatientId, cancellationToken)).IsFailure)
                return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));
            cancelledBy = AppointmentCancelledBy.Patient;
        }
        else if (guard.IsActiveEstablishment(appointment.EstablishmentId).IsFailure)
        {
            return Result.Failure<AppointmentResponse>(BookingErrors.AppointmentNotFound(command.AppointmentId));
        }

        var now = clock.GetUtcNow().UtcDateTime;
        Result<AppointmentResponse> outcome;
        using (accessor.Use(appointment.EstablishmentId, user.PatientId))
        {
            var cancelled = appointment.Cancel(cancelledBy, command.Reason, now);
            if (cancelled.IsFailure)
                return Result.Failure<AppointmentResponse>(cancelled.Error);

            if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } slot)
                agenda.RemoveOccupied(slot);

            await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
            appointment.ClearDomainEvents();
            using (systemAccess.Begin(AppointmentSystemReason.WaitlistSlotRelease))
            {
                await offers.OfferAsync(
                    new ReleasedSlot(appointment.EstablishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.ActLabel, appointment.SiteName, appointment.Start, appointment.End, appointment.PatientId)
                    {
                        PeriodStillHeld = true
                    },
                    cancellationToken);
                try
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
                catch (ConcurrentUpdateException)
                {
                    return Result.Failure<AppointmentResponse>(BookingErrors.InvalidTransition("The appointment was modified by another request."));
                }
            }

            outcome = Result.Success(appointment.ToResponse(now));

            await recalculator.TryRecomputeAsync(appointment.ProfessionalId, cancellationToken);
        }

        logger.LogInformation("Appointment {AppointmentId} cancelled by {CancelledBy}", appointment.Id, cancelledBy);
        return outcome;
    }
}
