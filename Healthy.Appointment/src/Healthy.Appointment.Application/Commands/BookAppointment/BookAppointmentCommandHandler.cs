using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Commands.BookAppointment;

/// <summary>
/// Réserve un créneau (D3, D4, D5, D12). Le patient réserve pour lui ou une personne à sa charge (<c>self-or-guardian</c>, 404 sinon). Paiement sur place : confirmé immédiatement ; paiement en ligne
/// (itération 17) : <c>pending_payment</c>, créneau retenu (<c>held</c>) et <c>appointment.payment-requested</c> ; les modes proposés viennent de <see cref="PaymentModeRule"/> (D6).
/// Dans le contexte de l'établissement de l'acte et sous le verrou du patient : au plus trois rendez-vous futurs avec un praticien (RG-035), pas de chevauchement (RG-034), puis le rendez-vous
/// et la période occupée sont écrits dans <b>une</b> transaction ; les contraintes d'exclusion tranchent la concurrence (RG-032). L'offre de liste d'attente est consommée dans la même transaction ; l'inscription n'est soldée ici que sur place (en ligne : à la confirmation).
/// </summary>
public sealed class BookAppointmentCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IBookingEligibility eligibility,
    IBookingPlanner planner,
    IAppointmentRepository appointments,
    IAgendaRepository agenda,
    IWaitlistRepository waitlist,
    IPatientLock patientLock,
    IEstablishmentContextAccessor accessor,
    IDomainEventDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    IOptions<BookingOptions> booking,
    TimeProvider clock,
    ILogger<BookAppointmentCommandHandler> logger) : ICommandHandler<BookAppointmentCommand, Result<AppointmentResponse>>
{
    /// <summary>Nombre maximal de rendez-vous futurs actifs d'un patient avec un praticien (RG-035).</summary>
    public const int MaxUpcomingPerProfessional = 3;

    public async Task<Result<AppointmentResponse>> HandleAsync(BookAppointmentCommand command, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure<AppointmentResponse>(BookingErrors.BookingNotAllowed());

        var patientId = command.PatientId ?? caller;
        if ((await guard.IsSelfOrGuardianAsync(patientId, cancellationToken)).IsFailure)
            return Result.Failure<AppointmentResponse>(BookingErrors.PatientNotFound());

        // US-005 c1 (consentement de l'appelant) puis US-003 c1 (profil du patient concerné) : après la portée, avant toute écriture.
        var eligible = await eligibility.CheckConsentAsync(caller, cancellationToken);
        if (eligible.IsSuccess)
            eligible = await eligibility.CheckProfileAsync(patientId, cancellationToken);
        if (eligible.IsFailure)
            return Result.Failure<AppointmentResponse>(eligible.Error);
        if (command.PaymentMode == AppointmentPaymentMode.Online && !booking.Value.OnlinePaymentEnabled)
            return Result.Failure<AppointmentResponse>(BookingErrors.PaymentModeUnavailable());

        var now = clock.GetUtcNow().UtcDateTime;
        var start = AgendaFormats.ToUtc(command.Start);
        WaitlistOffer? offer = null;
        if (command.WaitlistOfferId is { } offerId)
        {
            offer = await waitlist.GetOfferAsync(offerId, cancellationToken);
            if (offer is null)
                return Result.Failure<AppointmentResponse>(BookingErrors.OfferNotFound(offerId));
            if (offer.Status == WaitlistOffer.ConsumedStatus)
                return Result.Failure<AppointmentResponse>(BookingErrors.OfferTaken());
            if (!offer.IsOpenAt(now))
                return Result.Failure<AppointmentResponse>(BookingErrors.OfferExpired());
            if (offer.PatientId != patientId || offer.ProfessionalId != command.ProfessionalId || offer.SiteId != command.SiteId || offer.ActId != command.ActId || offer.Start != start)
                return Result.Failure<AppointmentResponse>(BookingErrors.InvalidSlot("The slot does not match the waitlist offer."));
        }

        var target = await planner.ResolveAsync(command.ProfessionalId, command.SiteId, command.ActId, cancellationToken);
        if (target.IsFailure)
            return Result.Failure<AppointmentResponse>(target.Error);
        if (!target.Value.Offer.Modes.Contains(command.PaymentMode))
            return Result.Failure<AppointmentResponse>(BookingErrors.PaymentModeUnavailable());

        var planned = await planner.PlanAsync(target.Value, command.ProfessionalId, command.SiteId, start, command.SlotId, null, cancellationToken);
        if (planned.IsFailure)
        {
            // US-037 c2 : avec une offre, un créneau déjà pris donne « offre prise », que la course soit perdue avant ou pendant l'enregistrement.
            var taken = offer is not null && planned.Error.Code == "appointment.slot_unavailable";
            return Result.Failure<AppointmentResponse>(taken ? BookingErrors.OfferTaken() : planned.Error);
        }

        Result<AppointmentResponse> outcome;
        using (accessor.Use(target.Value.EstablishmentId, caller))
        {
            await using (await patientLock.AcquireAsync(patientId, cancellationToken))
            {
                outcome = await BookLockedAsync(command, target.Value, planned.Value, patientId, caller, offer, now, cancellationToken);
            }

            if (outcome.IsSuccess)
                await recalculator.TryRecomputeAsync(command.ProfessionalId, cancellationToken);
        }

        return outcome;
    }

    private async Task<Result<AppointmentResponse>> BookLockedAsync(
        BookAppointmentCommand command, BookingTarget target, PlannedSlot planned, Guid patientId, Guid caller, WaitlistOffer? offer, DateTime now, CancellationToken cancellationToken)
    {
        if (await appointments.CountUpcomingActiveAsync(patientId, command.ProfessionalId, now, cancellationToken) >= MaxUpcomingPerProfessional)
            return Result.Failure<AppointmentResponse>(BookingErrors.TooManyUpcoming());
        if (await appointments.HasActiveOverlapAsync(patientId, planned.Start, planned.End, null, cancellationToken))
            return Result.Failure<AppointmentResponse>(BookingErrors.PatientOverlap());

        var id = Guid.NewGuid();
        var isOnline = command.PaymentMode == AppointmentPaymentMode.Online;
        // D4 : la retenue est bornée au début du rendez-vous.
        DateTime? holdExpiresAt = isOnline ? Min(now.AddMinutes(booking.Value.PaymentHoldMinutes), planned.Start) : null;
        var booked = AppointmentAggregate.Book(
            id, target.EstablishmentId, command.ProfessionalId, command.SiteId, command.ActId, patientId, caller, planned.Start, planned.End, command.PaymentMode,
            command.Type ?? AppointmentKind.First, target.Act.FeeXof, target.Act.Label, target.ProfessionalDisplayName, target.SiteName, target.FreeCancellationHours,
            AppointmentCode.Generate(), now, isOnline ? target.Offer.Online : null, holdExpiresAt);
        if (booked.IsFailure)
            return Result.Failure<AppointmentResponse>(booked.Error);

        var appointment = booked.Value;
        await appointments.AddAsync(appointment, cancellationToken);
        await agenda.AddOccupiedAsync(OccupiedSlot.CreateForAppointment(id, target.EstablishmentId, command.ProfessionalId, command.SiteId, planned.Start, planned.End, held: isOnline), cancellationToken);
        if (offer is not null)
        {
            offer.Consume();
            // En ligne, l'inscription n'est soldée qu'à la confirmation : une retenue abandonnée ne fait pas perdre sa place au patient.
            if (!isOnline && await waitlist.GetEntryAsync(offer.EntryId, cancellationToken) is { } entry)
                entry.Fulfil();
        }

        await dispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (OccupiedPeriodConflictException)
        {
            logger.LogInformation("Booking lost the race for professional {ProfessionalId}", command.ProfessionalId);
            return Result.Failure<AppointmentResponse>(offer is not null ? BookingErrors.OfferTaken() : BookingErrors.SlotUnavailable(await planner.ListAlternativesAsync(target, command.ProfessionalId, command.SiteId, planned.Start, null, cancellationToken)));
        }
        catch (PatientPeriodConflictException)
        {
            return Result.Failure<AppointmentResponse>(BookingErrors.PatientOverlap());
        }

        return Result.Success(appointment.ToResponse(now));
    }

    private static DateTime Min(DateTime first, DateTime second) => first < second ? first : second;
}
