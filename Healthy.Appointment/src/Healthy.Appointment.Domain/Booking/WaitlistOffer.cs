using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Booking;

/// <summary>
/// Offre d'un créneau libéré à un inscrit (table <c>WaitlistOffers</c>, D12, RG-040) : séquentielle (un inscrit à la fois, 30 minutes) et <b>non exclusive</b> : le créneau reste réservable
/// par tous. Sous RLS par patient (V13) ; <see cref="SlotEstablishmentId"/> ne sert qu'à l'enveloppe de l'événement publié.
/// </summary>
public sealed class WaitlistOffer : Entity, IPatientScoped
{
    /// <summary>Durée de validité d'une offre (RG-040).</summary>
    public static readonly TimeSpan Validity = TimeSpan.FromMinutes(30);

    /// <summary>Offre en cours.</summary>
    public const string OpenStatus = "open";

    /// <summary>Offre suivie d'une réservation de l'inscrit.</summary>
    public const string ConsumedStatus = "consumed";

    /// <summary>Offre échue, passée au suivant.</summary>
    public const string ExpiredStatus = "expired";

    private WaitlistOffer()
    {
    }

    /// <summary>Inscription qui reçoit l'offre.</summary>
    public Guid EntryId { get; private set; }

    /// <inheritdoc />
    public Guid PatientId { get; private set; }

    /// <summary>Patient qui reçoit le SMS (RG-039).</summary>
    public Guid RecipientPatientId { get; private set; }

    /// <summary>Établissement du créneau (enveloppe de l'événement).</summary>
    public Guid SlotEstablishmentId { get; private set; }

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Acte.</summary>
    public Guid ActId { get; private set; }

    /// <summary>Libellé de l'acte, figé à l'offre.</summary>
    public string ActLabel { get; private set; } = string.Empty;

    /// <summary>Nom du site, figé à l'offre.</summary>
    public string SiteName { get; private set; } = string.Empty;

    /// <summary>Nom du praticien, figé à l'offre.</summary>
    public string ProfessionalDisplayName { get; private set; } = string.Empty;

    /// <summary>Début du créneau (UTC).</summary>
    public DateTime Start { get; private set; }

    /// <summary>Fin du créneau (UTC).</summary>
    public DateTime End { get; private set; }

    /// <summary>Identifiant déterministe (UUID v5) du créneau offert.</summary>
    public Guid SlotId { get; private set; }

    /// <summary>
    /// Libération du créneau à laquelle l'offre répond (REV-16-005) : chaque libération redonne droit à une offre, y compris au même inscrit ; l'offre suivante, après échéance,
    /// garde la même valeur pour ne pas re-solliciter un inscrit resté sans réponse.
    /// </summary>
    public Guid ReleaseId { get; private set; }

    /// <summary>Échéance (UTC).</summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary><see cref="OpenStatus"/>, <see cref="ConsumedStatus"/> ou <see cref="ExpiredStatus"/>.</summary>
    public string Status { get; private set; } = OpenStatus;

    /// <summary>Crée l'offre d'un créneau libéré pour une inscription.</summary>
    public static WaitlistOffer Create(
        WaitlistEntry entry, Guid establishmentId, Guid siteId, Guid actId, string actLabel, string siteName, DateTime start, DateTime end, Guid slotId, DateTime now, Guid releaseId = default) => new()
        {
            EntryId = entry.Id,
            PatientId = entry.PatientId,
            RecipientPatientId = entry.RegisteredByPatientId,
            SlotEstablishmentId = establishmentId,
            ProfessionalId = entry.ProfessionalId,
            SiteId = siteId,
            ActId = actId,
            ActLabel = actLabel,
            SiteName = siteName,
            ProfessionalDisplayName = entry.ProfessionalDisplayName,
            Start = DateTime.SpecifyKind(start, DateTimeKind.Utc),
            End = DateTime.SpecifyKind(end, DateTimeKind.Utc),
            SlotId = slotId,
            ReleaseId = releaseId,
            ExpiresAt = DateTime.SpecifyKind(now + Validity, DateTimeKind.Utc)
        };

    /// <summary>L'offre est ouverte et non échue.</summary>
    public bool IsOpenAt(DateTime nowUtc) => Status == OpenStatus && ExpiresAt > nowUtc;

    /// <summary>Marque l'offre comme suivie d'une réservation.</summary>
    public void Consume() => Status = ConsumedStatus;

    /// <summary>
    /// Ramène l'échéance à l'instant donné (compte supprimé) : l'offre n'est plus utilisable et la tâche périodique la fait passer à l'inscrit suivant.
    /// </summary>
    public void EndAt(DateTime nowUtc)
    {
        if (ExpiresAt > nowUtc)
            ExpiresAt = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
    }

    /// <summary>Marque l'offre comme échue.</summary>
    public void Expire() => Status = ExpiredStatus;
}
