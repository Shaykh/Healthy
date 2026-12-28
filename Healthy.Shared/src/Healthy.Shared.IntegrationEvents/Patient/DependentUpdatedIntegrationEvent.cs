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
    /// <summary>
    /// Noms des champs de profil manquants pour réserver de la personne à charge (RG-005 : <c>firstName</c>, <c>lastName</c>, <c>dateOfBirth</c>, <c>gender</c>), jamais de valeur ; vide : profil complet.
    /// Champ additif (itération 16) : <see langword="null"/> (absent) signifie inconnu.
    /// </summary>
    public IReadOnlyList<string>? MissingFields { get; init; }
}
