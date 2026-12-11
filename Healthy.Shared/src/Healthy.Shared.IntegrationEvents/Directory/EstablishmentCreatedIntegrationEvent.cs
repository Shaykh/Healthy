namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.establishment-created</c>) à la création d'un établissement en brouillon (D9). Consommé par Staff, qui crée l'appartenance du créateur
/// (<c>establishment_admin</c>, plus <c>practitioner</c> pour un cabinet, RG-016). L'établissement est celui de l'enveloppe (<see cref="IntegrationEvent.EstablishmentId"/>).
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentCreatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Type de l'établissement (<c>practice</c>, <c>clinic</c>, <c>medical_centre</c>, <c>hospital</c> ou <c>maternity</c>).</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Identifiant Keycloak du créateur.</summary>
    public string CreatedByKeycloakUserId { get; init; } = string.Empty;
}
