namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié quand la suppression est effective (anonymisation faite, D10). Identifiants seuls. Routing key <c>patient.account-deleted</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientAccountDeletedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }

    /// <summary>
    /// Proches anonymisés par la même suppression, faute d'autre responsable (REV-16-009). Champ additif : un message qui ne le porte pas se lit comme une liste vide.
    /// </summary>
    public IReadOnlyList<Guid> AnonymisedDependentIds { get; init; } = [];
}
