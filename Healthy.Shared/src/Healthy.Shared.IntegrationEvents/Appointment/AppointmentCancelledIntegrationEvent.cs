namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Integration event published when an appointment is cancelled.
/// </summary>
public sealed record AppointmentCancelledIntegrationEvent : IntegrationEvent
{
    public Guid AppointmentId { get; init; }
    public Guid PatientId { get; init; }
    public string Reason { get; init; } = string.Empty;
}
