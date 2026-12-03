namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est créé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentCreatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Identifiant du membre du personnel.</summary>
    public Guid StaffId { get; init; }
    /// <summary>Date et heure de début du rendez-vous.</summary>
    public DateTime StartTime { get; init; }
    /// <summary>Date et heure de fin du rendez-vous.</summary>
    public DateTime EndTime { get; init; }
}
