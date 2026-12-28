namespace Healthy.Appointment.Domain.Booking;

/// <summary>
/// Projection de <c>directory.listing-changed</c> (table <c>Listings</c>, D8) : fiche publiée d'un praticien ou d'un établissement. Condition de <c>listAvailableSlots</c> et de la
/// réservation. Données publiques (nom affiché et drapeau) : <b>hors RLS</b>, exception figée par un test d'architecture. Clé : (<see cref="Kind"/>, <see cref="TargetId"/>).
/// </summary>
public sealed class ListingEntry
{
    /// <summary>Cible : un praticien.</summary>
    public const string ProfessionalKind = "professional";

    /// <summary>Cible : un établissement.</summary>
    public const string EstablishmentKind = "establishment";

    /// <summary><see cref="ProfessionalKind"/> ou <see cref="EstablishmentKind"/>.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Praticien ou établissement.</summary>
    public Guid TargetId { get; set; }

    /// <summary>Nom affiché de la fiche.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>La fiche est visible dans l'annuaire (RG-020).</summary>
    public bool Published { get; set; }

    /// <summary>Date (UTC) du dernier événement appliqué : un événement plus ancien est ignoré.</summary>
    public DateTime LastEventAt { get; set; }
}
