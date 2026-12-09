namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-verified</c>) lorsqu'un professionnel est vérifié, et de nouveau à la levée d'une suspension (<c>suspended</c> vers <c>verified</c>, D10).
/// Consommé par Directory (projection <c>establishment_practitioners</c>, publication), Staff (octroi du rôle <c>practitioner</c> au créateur non vérifié d'un cabinet, RG-016, file <c>staff.practitioner-grant</c>) et Notification. Identifiants et codes de référentiel seulement.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ProfessionalVerifiedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Code de la profession (référentiel <c>professions</c>).</summary>
    public string Profession { get; init; } = string.Empty;
    /// <summary>Codes des spécialités (référentiel <c>specialties</c>).</summary>
    public IReadOnlyList<string> SpecialtyCodes { get; init; } = [];
    /// <summary>Date (UTC) de la vérification.</summary>
    public DateTime VerifiedAt { get; init; }
    /// <summary>Identifiant Keycloak de la vérificatrice.</summary>
    public string VerifiedBy { get; init; } = string.Empty;
}
