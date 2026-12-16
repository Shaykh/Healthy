namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à la modification d'une personne à charge. Alimente la projection <c>guardianships</c> (D5). Routing key <c>patient.dependent-updated</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record DependentUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Personne à charge.</summary>
    public Guid DependentPatientId { get; init; }
    /// <summary>Responsable à l'origine de la modification.</summary>
    public Guid GuardianPatientId { get; init; }
    /// <summary>Nature du lien.</summary>
    public string Relationship { get; init; } = string.Empty;
    /// <summary><c>legal_representative</c> ou <c>caregiver</c>.</summary>
    public string GuardianKind { get; init; } = string.Empty;
    /// <summary>Noms des champs modifiés.</summary>
    public IReadOnlyList<string> ChangedFields { get; init; } = [];
}
