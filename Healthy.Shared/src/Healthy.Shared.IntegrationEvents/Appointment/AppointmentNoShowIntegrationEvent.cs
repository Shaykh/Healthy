namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Integration event published when an appointment is marked as no-show.
/// </summary>
public sealed record AppointmentNoShowIntegrationEvent : IntegrationEvent
{
    public Guid AppointmentId { get; init; }
    public Guid PatientId { get; init; }
}
