namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Integration event published when an appointment is confirmed.
/// </summary>
public sealed record AppointmentConfirmedIntegrationEvent : IntegrationEvent
{
    public Guid AppointmentId { get; init; }
    public Guid PatientId { get; init; }
}
