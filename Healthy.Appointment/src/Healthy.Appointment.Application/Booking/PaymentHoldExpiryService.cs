using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.Booking;

/// <summary>
/// Passe de la tâche d'expiration des retenues (D4, RG-034). Sous la portée système : chaque rendez-vous <c>pending_payment</c> échu est verrouillé (<c>SKIP LOCKED</c>, plusieurs instances sans doublon),
/// passe à <c>expired</c>, libère sa période, sert la liste d'attente et écrit <c>appointment.expired</c>, dans une transaction par rendez-vous.
/// </summary>
public sealed class PaymentHoldExpiryService(
    IPaymentHoldGate gate,
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IWaitlistOfferService offers,
    IAppointmentSystemAccess systemAccess,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    TimeProvider clock,
    ILogger<PaymentHoldExpiryService> logger)
{
    /// <summary>Nombre maximal de retenues traitées par passe.</summary>
    public const int BatchSize = 50;

    /// <summary>Exécute une passe ; rend le nombre de rendez-vous expirés.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var system = systemAccess.Begin(AppointmentSystemReason.PaymentHoldExpiry);
        var now = clock.GetUtcNow().UtcDateTime;
        var expired = 0;
        foreach (var hold in await appointments.ListExpiredHoldsAsync(now, BatchSize, cancellationToken))
        {
            try
            {
                using (accessor.Use(hold.EstablishmentId))
                {
                    if (await gate.RunAsync(ct => ExpireAsync(hold.AppointmentId, now, ct), cancellationToken) is not { } professionalId)
                        continue;

                    expired++;
                    await recalculator.TryRecomputeAsync(professionalId, cancellationToken);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Le rendez-vous reste en attente : la passe suivante le reprend.
                logger.LogError(exception, "Payment hold of appointment {AppointmentId} could not be expired", hold.AppointmentId);
            }
        }

        if (expired > 0)
            logger.LogInformation("Payment holds expired: {Count}", expired);
        return expired;
    }

    private async Task<Guid?> ExpireAsync(Guid appointmentId, DateTime now, CancellationToken cancellationToken)
    {
        if (!await gate.TryLockExpiredHoldAsync(appointmentId, now, cancellationToken))
            return null;

        var appointment = await appointments.GetAsync(appointmentId, cancellationToken);
        if (appointment is null || appointment.Expire(now).IsFailure)
            return null;

        if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } slot)
            agenda.RemoveOccupied(slot);

        await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        if (appointment.Start > now)
        {
            await offers.OfferAsync(
                new ReleasedSlot(appointment.EstablishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.ActLabel, appointment.SiteName,
                    appointment.Start, appointment.End, appointment.PatientId)
                {
                    PeriodStillHeld = true
                },
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return appointment.ProfessionalId;
    }
}
