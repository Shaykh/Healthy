namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié quand une reconnexion annule la demande de suppression (RG-007, D10). Routing key <c>patient.deletion-cancelled</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PatientDeletionCancelledIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Date (UTC) de l'annulation.</summary>
    public DateTime CancelledAt { get; init; }
}
