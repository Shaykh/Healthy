namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié quand la suppression est effective (anonymisation faite, D10). Identifiant seul. Routing key <c>patient.account-deleted</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientAccountDeletedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
}
