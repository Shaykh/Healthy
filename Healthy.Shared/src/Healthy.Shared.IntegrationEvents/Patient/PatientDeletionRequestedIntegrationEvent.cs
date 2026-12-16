namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié à la demande de suppression de compte (RG-007, D10). Routing key <c>patient.deletion-requested</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientDeletionRequestedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Date (UTC) de la demande.</summary>
    public DateTime RequestedAt { get; init; }
    /// <summary>Date d'effet (+30 jours).</summary>
    public DateTime EffectiveAt { get; init; }
}
