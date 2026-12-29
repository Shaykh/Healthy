using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetBookingConditions;

/// <summary>
/// Rend le tarif, l'acompte, les modes de paiement et le délai d'annulation gratuite (RG-036, D2). Modes et montant en ligne : <see cref="PaymentModeRule"/> (D5, D6). Mêmes refus <c>409</c> <c>appointment.not_bookable</c>
/// que la réservation (fiche non publiée, suspension, acte non réservable, site inconnu).
/// </summary>
public sealed class GetBookingConditionsQueryHandler(IBookingPlanner planner) : IQueryHandler<GetBookingConditionsQuery, Result<BookingConditionsResponse>>
{
    public async Task<Result<BookingConditionsResponse>> HandleAsync(GetBookingConditionsQuery query, CancellationToken cancellationToken)
    {
        if (query.ProfessionalId is not { } professionalId || professionalId == Guid.Empty)
            return Result.Failure<BookingConditionsResponse>(AgendaErrors.InvalidSlotQuery("The professionalId parameter is required."));
        if (query.SiteId is not { } siteId || siteId == Guid.Empty)
            return Result.Failure<BookingConditionsResponse>(AgendaErrors.InvalidSlotQuery("The siteId parameter is required."));
        if (query.ActId is not { } actId || actId == Guid.Empty)
            return Result.Failure<BookingConditionsResponse>(AgendaErrors.InvalidSlotQuery("The actId parameter is required."));

        var target = await planner.ResolveAsync(professionalId, siteId, actId, cancellationToken);
        if (target.IsFailure)
            return Result.Failure<BookingConditionsResponse>(target.Error);

        var act = target.Value.Act;
        var offer = target.Value.Offer;
        // D10 : après le délai gratuit, un acompte est retenu, un tarif entier est remboursé.
        var lateRefund = offer.Online is null ? null : offer.Online.Kind == OnlineAmountKind.Deposit ? "retained" : "refunded";
        return Result.Success(new BookingConditionsResponse(
            professionalId, siteId, actId, act.Label, act.DurationMinutes, act.FeeXof, act.DepositXof, offer.Modes, target.Value.FreeCancellationHours,
            offer.Online?.AmountXof, offer.Online?.Kind, lateRefund));
    }
}
