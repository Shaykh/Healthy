using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.Booking;

/// <summary>Annulation en masse des rendez-vous à venir (suspension d'un praticien ou d'un établissement, D10) : annulés « par l'établissement », créneaux libérés, offres de liste d'attente.</summary>
public interface IUpcomingAppointmentsCanceller
{
    /// <summary>
    /// <b>Dans le contexte d'établissement et la portée système de l'appelant.</b> Annule les rendez-vous actifs à venir de l'établissement actif (ceux du praticien si donné), libère leurs
    /// créneaux, écrit les événements d'annulation par l'outbox et enregistre ; rend le nombre de rendez-vous annulés.
    /// </summary>
    Task<int> CancelAsync(Guid? professionalId, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class UpcomingAppointmentsCanceller(
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<UpcomingAppointmentsCanceller> logger) : IUpcomingAppointmentsCanceller
{
    /// <inheritdoc />
    public async Task<int> CancelAsync(Guid? professionalId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var upcoming = await appointments.ListUpcomingActiveAsync(professionalId, now, cancellationToken);
        var cancelled = 0;
        foreach (var appointment in upcoming)
        {
            if (appointment.Cancel(AppointmentCancelledBy.Establishment, null, now).IsFailure)
                continue;

            if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } slot)
                agenda.RemoveOccupied(slot);

            await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
            appointment.ClearDomainEvents();
            cancelled++;
        }

        if (cancelled > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Upcoming appointments cancelled by suspension: {Count}", cancelled);
        return cancelled;
    }
}
