namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à l'ajout d'une personne à charge. Alimente la projection <c>guardianships</c> (D5). Routing key <c>patient.dependent-added</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record DependentAddedIntegrationEvent : IntegrationEvent
{
    /// <summary>Responsable (l'appelant).</summary>
    public Guid GuardianPatientId { get; init; }
    /// <summary>Personne à charge créée.</summary>
    public Guid DependentPatientId { get; init; }
    /// <summary>Nature du lien.</summary>
    public string Relationship { get; init; } = string.Empty;
    /// <summary>Vrai pour un représentant légal.</summary>
    public bool LegalRepresentative { get; init; }
    /// <summary><c>legal_representative</c> ou <c>caregiver</c> (équivaut à <c>LegalRepresentative</c>).</summary>
    public string GuardianKind { get; init; } = string.Empty;
    /// <summary>
    /// Noms des champs de profil manquants pour réserver de la personne à charge (RG-005 : <c>firstName</c>, <c>lastName</c>, <c>dateOfBirth</c>, <c>gender</c>), jamais de valeur ; vide : profil complet.
    /// Champ additif (itération 16) : <see langword="null"/> (absent) signifie inconnu.
    /// </summary>
    public IReadOnlyList<string>? MissingFields { get; init; }
}
