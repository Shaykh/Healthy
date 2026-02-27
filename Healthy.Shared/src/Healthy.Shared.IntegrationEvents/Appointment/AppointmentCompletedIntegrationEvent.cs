namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Integration event published when an appointment is completed.
/// </summary>
public sealed record AppointmentCompletedIntegrationEvent : IntegrationEvent
{
    public Guid AppointmentId { get; init; }
    public Guid PatientId { get; init; }
}
