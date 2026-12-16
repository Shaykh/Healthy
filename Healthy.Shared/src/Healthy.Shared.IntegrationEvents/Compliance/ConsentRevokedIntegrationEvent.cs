namespace Healthy.Shared.IntegrationEvents.Compliance;

/// <summary>
/// Publié (<c>compliance.consent-revoked</c>) lorsqu'un consentement est retiré (D4) ; <c>GrantedByPatientId</c> reste le patient qui l'avait accordé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record ConsentRevokedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du consentement.</summary>
    public Guid ConsentId { get; init; }
    /// <summary>Patient concerné.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Nature : <c>terms_of_use</c>, <c>data_processing</c>, puis les valeurs de la version 2.</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Version du texte (ex. <c>2026-12</c>).</summary>
    public string Version { get; init; } = string.Empty;
    /// <summary>Patient qui a accordé le consentement (représentant légal pour une personne à charge, RG-004).</summary>
    public Guid GrantedByPatientId { get; init; }
}
