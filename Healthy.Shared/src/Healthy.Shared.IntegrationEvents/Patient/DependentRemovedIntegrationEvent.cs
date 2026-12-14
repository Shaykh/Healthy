namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié au retrait du lien de responsabilité de l'appelant (la personne n'est pas supprimée). Alimente la projection <c>guardianships</c> (D5). Routing key <c>patient.dependent-removed</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record DependentRemovedIntegrationEvent : IntegrationEvent
{
    /// <summary>Personne à charge.</summary>
    public Guid DependentPatientId { get; init; }
    /// <summary>Responsable dont le lien est retiré.</summary>
    public Guid GuardianPatientId { get; init; }
    /// <summary>Date (UTC) du retrait.</summary>
    public DateTime RemovedAt { get; init; }
}
