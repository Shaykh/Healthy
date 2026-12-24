using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;

namespace Healthy.Appointment.Application.Booking;

/// <summary>Créneau libéré (annulation ou déplacement), avec les libellés figés du rendez-vous qui le libère.</summary>
/// <param name="ReleasingPatientId">Patient du rendez-vous libéré, exclu des candidats, ou <see langword="null"/> (offre échue).</param>
public sealed record ReleasedSlot(
    Guid EstablishmentId, Guid ProfessionalId, Guid SiteId, Guid ActId, string ActLabel, string SiteName, DateTime Start, DateTime End, Guid? ReleasingPatientId)
{
    /// <summary>Libération en cours : une nouvelle valeur à chaque instance ; la tâche d'échéance reprend celle de l'offre échue.</summary>
    public Guid ReleaseId { get; init; } = Guid.NewGuid();

    /// <summary>La période libérée n'est pas encore enregistrée comme supprimée : elle ne compte pas comme occupée dans le contrôle du créneau.</summary>
    public bool PeriodStillHeld { get; init; }
}

/// <summary>Offre d'un créneau libéré à la liste d'attente (D12) : une offre à la fois, au plus ancien inscrit dont la fenêtre contient le créneau.</summary>
public interface IWaitlistOfferService
{
    /// <summary>
    /// <b>Portée système requise.</b> Crée l'offre du créneau pour le premier candidat et écrit <c>appointment.slot-released</c> par l'outbox ; l'enregistrement est celui de l'appelant.
    /// Jamais deux offres ouvertes pour un même créneau : une nouvelle libération remplace l'offre restée ouverte. Aucune offre si le créneau n'est plus réservable
    /// (mêmes contrôles que la réservation). Rend <see langword="true"/> si une offre est créée.
    /// </summary>
    Task<bool> OfferAsync(ReleasedSlot slot, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class WaitlistOfferService(IWaitlistRepository waitlist, IBookingPlanner planner, IOutboxWriter outbox, TimeProvider clock) : IWaitlistOfferService
{
    /// <summary>Clé de routage de l'événement.</summary>
    public const string RoutingKey = "appointment.slot-released";

    /// <inheritdoc />
    public async Task<bool> OfferAsync(ReleasedSlot slot, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var slotId = SlotId.Create(slot.ProfessionalId, slot.SiteId, slot.ActId, slot.Start);
        // Une offre peut avoir été expirée en mémoire par l'appelant : le statut suivi fait foi.
        var open = (await waitlist.ListOpenOffersForSlotAsync(slotId, cancellationToken)).Where(o => o.Status == WaitlistOffer.OpenStatus).ToList();
        if (open.Any(o => o.ReleaseId == slot.ReleaseId && o.IsOpenAt(now)))
            return false;

        var candidates = await waitlist.ListCandidatesAsync(slot.ProfessionalId, slot.Start, slotId, slot.ReleaseId, now, cancellationToken);
        var candidate = candidates.FirstOrDefault(c => c.PatientId != slot.ReleasingPatientId);
        if (candidate is null || !await IsStillBookableAsync(slot, slotId, cancellationToken))
            return false;

        foreach (var stale in open)
            stale.Expire();

        var offer = WaitlistOffer.Create(candidate, slot.EstablishmentId, slot.SiteId, slot.ActId, slot.ActLabel, slot.SiteName, slot.Start, slot.End, slotId, now, slot.ReleaseId);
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

    private async Task<bool> IsStillBookableAsync(ReleasedSlot slot, Guid slotId, CancellationToken cancellationToken)
    {
        var target = await planner.ResolveAsync(slot.ProfessionalId, slot.SiteId, slot.ActId, cancellationToken);
        if (target.IsFailure)
            return false;

        (DateTime Start, DateTime End)? ownPeriod = slot.PeriodStillHeld ? (slot.Start, slot.End) : null;
        return (await planner.PlanAsync(target.Value, slot.ProfessionalId, slot.SiteId, slot.Start, slotId, ownPeriod, cancellationToken)).IsSuccess;
    }
}
