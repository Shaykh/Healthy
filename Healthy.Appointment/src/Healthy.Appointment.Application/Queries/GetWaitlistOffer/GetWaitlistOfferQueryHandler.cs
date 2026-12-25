using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetWaitlistOffer;

/// <summary>
/// Lit une offre : le destinataire ou le patient visé (par la RLS patient et les personnes à charge), <c>404</c> sinon. Offre échue : <c>409</c> <c>appointment.offer_expired</c> ;
/// offre consommée ou créneau devenu occupé : <c>409</c> <c>appointment.offer_taken</c>.
/// </summary>
public sealed class GetWaitlistOfferQueryHandler(ICurrentUser user, IAccessGuard guard, IWaitlistRepository waitlist, IProfessionalWindowsReader windows, TimeProvider clock)
    : IQueryHandler<GetWaitlistOfferQuery, Result<WaitlistOfferResponse>>
{
    public async Task<Result<WaitlistOfferResponse>> HandleAsync(GetWaitlistOfferQuery query, CancellationToken cancellationToken)
    {
        var offer = user.PatientId is null ? null : await waitlist.GetOfferAsync(query.OfferId, cancellationToken);
        if (offer is null || (user.PatientId != offer.RecipientPatientId && (await guard.IsSelfOrGuardianAsync(offer.PatientId, cancellationToken)).IsFailure))
            return Result.Failure<WaitlistOfferResponse>(BookingErrors.OfferNotFound(query.OfferId));

        if (offer.Status == WaitlistOffer.ConsumedStatus)
            return Result.Failure<WaitlistOfferResponse>(BookingErrors.OfferTaken());
        if (!offer.IsOpenAt(clock.GetUtcNow().UtcDateTime))
            return Result.Failure<WaitlistOfferResponse>(BookingErrors.OfferExpired());
        if ((await windows.ListOccupiedPeriodsAsync(offer.ProfessionalId, offer.Start, offer.End, cancellationToken)).Count > 0)
            return Result.Failure<WaitlistOfferResponse>(BookingErrors.OfferTaken());

        return Result.Success(offer.ToResponse());
    }
}
