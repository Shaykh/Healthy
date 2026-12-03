namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est terminé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentCompletedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
}
