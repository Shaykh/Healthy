namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est marqué comme manqué (no-show) : le patient ne s'est pas présenté.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentNoShowIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
}
