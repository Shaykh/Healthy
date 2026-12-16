namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à chaque modification du profil après la création. Aucune valeur de champ. Routing key <c>patient.profile-updated</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientProfileUpdatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Noms des champs modifiés, jamais les valeurs.</summary>
    public IReadOnlyList<string> ChangedFields { get; init; } = [];
    /// <summary>Date (UTC) de la modification.</summary>
    public DateTime UpdatedAt { get; init; }
}
