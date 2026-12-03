namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est confirmé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentConfirmedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
}
