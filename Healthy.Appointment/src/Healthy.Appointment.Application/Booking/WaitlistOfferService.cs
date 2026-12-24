using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Appointment.Application.Booking;

/// <summary>Créneau libéré (annulation, déplacement ou suspension), avec les libellés figés du rendez-vous qui le libère.</summary>
/// <param name="ReleasingPatientId">Patient du rendez-vous libéré, exclu des candidats, ou <see langword="null"/> (offre échue, suspension).</param>
public sealed record ReleasedSlot(
    Guid EstablishmentId, Guid ProfessionalId, Guid SiteId, Guid ActId, string ActLabel, string SiteName, DateTime Start, DateTime End, Guid? ReleasingPatientId);

/// <summary>Offre d'un créneau libéré à la liste d'attente (D12) : une offre à la fois, au plus ancien inscrit dont la fenêtre contient le créneau.</summary>
public interface IWaitlistOfferService
{
    /// <summary>
    /// <b>Portée système requise.</b> Crée l'offre du créneau pour le premier candidat (jamais deux offres ouvertes pour un même créneau) et écrit <c>appointment.slot-released</c> par l'outbox ;
    /// l'enregistrement est celui de l'appelant. Rend <see langword="true"/> si une offre est créée.
    /// </summary>
    Task<bool> OfferAsync(ReleasedSlot slot, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class WaitlistOfferService(IWaitlistRepository waitlist, IOutboxWriter outbox, TimeProvider clock) : IWaitlistOfferService
{
    /// <summary>Clé de routage de l'événement.</summary>
    public const string RoutingKey = "appointment.slot-released";

    /// <inheritdoc />
    public async Task<bool> OfferAsync(ReleasedSlot slot, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var slotId = SlotId.Create(slot.ProfessionalId, slot.SiteId, slot.ActId, slot.Start);
        var candidates = await waitlist.ListCandidatesAsync(slot.ProfessionalId, slot.Start, slotId, now, cancellationToken);
        var candidate = candidates.FirstOrDefault(c => c.PatientId != slot.ReleasingPatientId);
        if (candidate is null)
            return false;

        var offer = WaitlistOffer.Create(candidate, slot.EstablishmentId, slot.SiteId, slot.ActId, slot.ActLabel, slot.SiteName, slot.Start, slot.End, slotId, now);
        await waitlist.AddOfferAsync(offer, cancellationToken);
        await outbox.EnqueueAsync(
            RoutingKey,
            new SlotReleasedIntegrationEvent
            {
                SlotId = slotId,
                ProfessionalId = slot.ProfessionalId,
                SiteId = slot.SiteId,
                ActId = slot.ActId,
                Start = offer.Start,
                OfferId = offer.Id,
                WaitlistPatientId = offer.PatientId,
                RecipientPatientId = offer.RecipientPatientId,
                ExpiresAt = offer.ExpiresAt,
                EstablishmentId = slot.EstablishmentId,
                OccurredOn = now
            },
            cancellationToken);
        return true;
    }
}
