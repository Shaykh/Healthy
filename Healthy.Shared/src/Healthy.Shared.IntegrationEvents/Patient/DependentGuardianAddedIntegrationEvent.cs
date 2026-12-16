namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à l'ajout d'un second responsable. Alimente la projection <c>guardianships</c> (D5). Routing key <c>patient.dependent-guardian-added</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record DependentGuardianAddedIntegrationEvent : IntegrationEvent
{
    /// <summary>Personne à charge.</summary>
    public Guid DependentPatientId { get; init; }
    /// <summary>Second responsable ajouté.</summary>
    public Guid GuardianPatientId { get; init; }
    /// <summary>Représentant légal à l'origine de l'ajout.</summary>
    public Guid AddedByPatientId { get; init; }
    /// <summary><c>legal_representative</c> ou <c>caregiver</c>.</summary>
    public string GuardianKind { get; init; } = string.Empty;
}
