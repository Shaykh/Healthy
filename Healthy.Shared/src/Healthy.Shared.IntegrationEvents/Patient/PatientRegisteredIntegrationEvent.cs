namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à la création du patient (premier <c>updateMyPatientProfile</c>, D6). Consommé par Patient (synchronisation Keycloak : claim <c>patient_id</c>) et par Notification (projection <c>patient_contacts</c>, D8). Le téléphone n'y figure que par exception de la règle 6.3. Routing key <c>patient.registered</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientRegisteredIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Identifiant Keycloak (<c>sub</c>) du compte.</summary>
    public string KeycloakUserId { get; init; } = string.Empty;
    /// <summary>Date (UTC) d'inscription.</summary>
    public DateTime RegisteredAt { get; init; }
    /// <summary>Canal : <c>app</c>, <c>web</c> ou <c>secretariat</c>.</summary>
    public string Channel { get; init; } = string.Empty;
    /// <summary>Téléphone E.164 repris du compte (jamais journalisé).</summary>
    public string Phone { get; init; } = string.Empty;
}
