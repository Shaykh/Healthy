namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Événement d'intégration publié lorsqu'un rendez-vous est reprogrammé.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentRescheduledIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Date et heure de début avant la reprogrammation.</summary>
    public DateTime OldStartTime { get; init; }
    /// <summary>Date et heure de fin avant la reprogrammation.</summary>
    public DateTime OldEndTime { get; init; }
    /// <summary>Nouvelle date et heure de début.</summary>
    public DateTime NewStartTime { get; init; }
    /// <summary>Nouvelle date et heure de fin.</summary>
    public DateTime NewEndTime { get; init; }
}
