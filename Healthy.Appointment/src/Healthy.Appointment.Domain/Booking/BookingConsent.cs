namespace Healthy.Appointment.Domain.Booking;

/// <summary>
/// Projection de <c>compliance.consent-granted</c> et <c>-revoked</c>, nature « traitement des données » seulement (US-005 c1, RG-009) : une ligne par consentement. Le retrait est
/// <b>définitif</b> pour un <see cref="ConsentId"/> (un rétablissement crée un autre consentement) : la projection est insensible à l'ordre et au rejeu sans comparer de dates.
/// Identifiants seulement, <b>hors RLS</b> (consommateurs sans contexte patient), exception figée par un test d'architecture.
/// </summary>
public sealed class BookingConsent
{
    /// <summary>Nature projetée (valeur de <c>ConsentKinds.DataProcessing</c> de Compliance).</summary>
    public const string DataProcessingKind = "data_processing";

    /// <summary>Consentement.</summary>
    public Guid ConsentId { get; set; }

    /// <summary>Patient qui a consenti.</summary>
    public Guid PatientId { get; set; }

    /// <summary>Le consentement a été retiré.</summary>
    public bool Revoked { get; set; }
}
