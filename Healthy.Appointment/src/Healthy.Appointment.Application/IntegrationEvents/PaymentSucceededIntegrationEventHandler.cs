using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Logging;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>payment.succeeded</c> (RG-061, RG-063, D9). En attente : confirme. Expiré : reprend le créneau encore libre sous <c>slots_no_overlap</c> et confirme. Sinon (créneau pris ou plus
/// réservable, annulé, passé) : publie <c>appointment.payment-unapplied</c>, et Payment rembourse. Un paiement déjà traité est sans effet, même si le rendez-vous a été annulé ensuite.
/// Sous le verrou du patient (limite de 3 et chevauchements, RG-035) et le verrou de ligne du rendez-vous.
/// </summary>
public sealed class PaymentSucceededIntegrationEventHandler(
    IPaymentHoldGate gate,
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IWaitlistRepository waitlist,
    IBookingEligibilityRepository eligibility,
    IPatientLock patientLock,
    IAppointmentSystemAccess systemAccess,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    TimeProvider clock,
    ILogger<PaymentSucceededIntegrationEventHandler> logger) : IIntegrationEventHandler<PaymentSucceededIntegrationEvent>
{
    /// <summary>Nombre maximal de rendez-vous futurs actifs d'un patient avec un praticien (RG-035), recontrôlé à la reprise d'un créneau.</summary>
    private const int MaxUpcomingPerProfessional = Commands.BookAppointment.BookAppointmentCommandHandler.MaxUpcomingPerProfessional;

    public async Task HandleAsync(PaymentSucceededIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("payment.succeeded carries no establishment.");

        // La portée système est ouverte avant toute connexion : l'intercepteur la lit à l'ouverture.
        using var system = systemAccess.Begin(AppointmentSystemReason.PaymentResult);
        using var establishment = accessor.Use(establishmentId);
        var found = await appointments.GetAsync(integrationEvent.AppointmentId, cancellationToken)
            ?? throw new PermanentIntegrationEventException("payment.succeeded refers to an unknown appointment.");

        var professionalId = found.ProfessionalId;
        bool changed;
        await using (await patientLock.AcquireAsync(found.PatientId, cancellationToken))
        {
            try
            {
                changed = await gate.RunAsync(ct => ApplyAsync(integrationEvent, slotLost: false, ct), cancellationToken);
            }
            catch (Exception exception) when (exception is OccupiedPeriodConflictException or PatientPeriodConflictException)
            {
                // La transaction de reprise est annulée : le refus de la contrainte est constaté dans une transaction neuve.
                changed = await gate.RunAsync(ct => ApplyAsync(integrationEvent, slotLost: true, ct), cancellationToken);
            }
        }

        if (changed)
            await recalculator.TryRecomputeAsync(professionalId, cancellationToken);
    }

    private async Task<bool> ApplyAsync(PaymentSucceededIntegrationEvent integrationEvent, bool slotLost, CancellationToken cancellationToken)
    {
        await gate.LockAsync(integrationEvent.AppointmentId, cancellationToken);
        var appointment = await appointments.GetAsync(integrationEvent.AppointmentId, cancellationToken)
            ?? throw new PermanentIntegrationEventException("payment.succeeded refers to an unknown appointment.");
        var paymentId = integrationEvent.PaymentId;
        if (appointment.HasProcessedPayment(paymentId))
            return false;

        var now = clock.GetUtcNow().UtcDateTime;
        switch (appointment.Status)
        {
            case AppointmentStatus.PendingPayment when appointment.Start > now:
                if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } held)
                    held.Confirm();
                await ConfirmAsync(appointment, paymentId, now, cancellationToken);
                break;
            case AppointmentStatus.PendingPayment:
                // La retenue est bornée au début : le rendez-vous commencé expire, et le paiement est remboursé.
                if (await agenda.GetOccupiedAsync(appointment.Id, cancellationToken) is { } past)
                    agenda.RemoveOccupied(past);
                appointment.Expire(now);
                appointment.MarkPaymentUnapplied(paymentId, PaymentUnappliedReason.AppointmentPast, now);
                break;
            case AppointmentStatus.Expired:
                var refusal = slotLost ? PaymentUnappliedReason.SlotUnavailable : await RefusalOfReprisalAsync(appointment, now, cancellationToken);
                if (refusal is not null)
                {
                    appointment.MarkPaymentUnapplied(paymentId, refusal, now);
                    break;
                }

                await agenda.AddOccupiedAsync(
                    OccupiedSlot.CreateForAppointment(appointment.Id, appointment.EstablishmentId, appointment.ProfessionalId, appointment.SiteId, appointment.Start, appointment.End),
                    cancellationToken);
                await ConfirmAsync(appointment, paymentId, now, cancellationToken);
                break;
            case AppointmentStatus.Cancelled:
                appointment.MarkPaymentUnapplied(paymentId, PaymentUnappliedReason.AppointmentCancelled, now);
                break;
            default:
                // Déjà confirmé (ou au-delà) par un autre paiement : ce second encaissement est à rembourser.
                appointment.MarkPaymentUnapplied(paymentId, PaymentUnappliedReason.SlotUnavailable, now);
                break;
        }

        await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task ConfirmAsync(AppointmentAggregate appointment, Guid paymentId, DateTime now, CancellationToken cancellationToken)
    {
        var confirmed = appointment.ConfirmPayment(paymentId, now);
        if (confirmed.IsFailure)
            throw new InvalidOperationException($"The appointment cannot be confirmed: {confirmed.Error.Code}.");
        logger.LogInformation("Appointment {AppointmentId} confirmed by payment {PaymentId}", appointment.Id, paymentId);

        // L'inscription en liste d'attente dont vient la réservation n'est soldée qu'ici ; retirée entre-temps, elle le reste.
        var slotId = SlotId.Create(appointment.ProfessionalId, appointment.SiteId, appointment.ActId, appointment.Start);
        if (await waitlist.GetConsumedOfferAsync(appointment.PatientId, slotId, cancellationToken) is { } offer
            && await waitlist.GetEntryAsync(offer.EntryId, cancellationToken) is { Status: WaitlistEntry.ActiveStatus } entry)
            entry.Fulfil();
    }

    /// <summary>Raison qui interdit de reprendre le créneau d'un rendez-vous expiré, ou <see langword="null"/> ; l'occupation du créneau est tranchée par les contraintes d'exclusion.</summary>
    private async Task<string?> RefusalOfReprisalAsync(AppointmentAggregate appointment, DateTime now, CancellationToken cancellationToken)
    {
        if (appointment.Start <= now)
            return PaymentUnappliedReason.AppointmentPast;
        if (await eligibility.GetProfileAsync(appointment.PatientId, cancellationToken) is { Erased: true })
            return PaymentUnappliedReason.AppointmentCancelled;

        var state = await agenda.GetProfessionalStateAsync(appointment.ProfessionalId, cancellationToken);
        var settings = await agenda.GetSettingsAsync(cancellationToken);
        if (state?.IsSuspendedAt(now) == true || settings?.IsSuspendedAt(now) == true
            || !(await agenda.ListMembershipsAsync(appointment.ProfessionalId, cancellationToken)).Any(m => m.IsActivePractitioner)
            || await appointments.CountUpcomingActiveAsync(appointment.PatientId, appointment.ProfessionalId, now, cancellationToken) >= MaxUpcomingPerProfessional
            || await appointments.HasActiveOverlapAsync(appointment.PatientId, appointment.Start, appointment.End, appointment.Id, cancellationToken))
            return PaymentUnappliedReason.SlotUnavailable;

        return null;
    }
}
