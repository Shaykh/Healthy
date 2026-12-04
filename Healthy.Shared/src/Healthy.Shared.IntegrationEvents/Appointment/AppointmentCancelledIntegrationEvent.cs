namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est annulé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentCancelledIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Motif de l'annulation (texte libre, peut contenir une information de santé).</summary>
    public string Reason { get; init; } = string.Empty;
}
