namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Integration event published when an appointment is rescheduled.
/// </summary>
public sealed record AppointmentRescheduledIntegrationEvent : IntegrationEvent
{
    public Guid AppointmentId { get; init; }
    public Guid PatientId { get; init; }
    public DateTime OldStartTime { get; init; }
    public DateTime OldEndTime { get; init; }
    public DateTime NewStartTime { get; init; }
    public DateTime NewEndTime { get; init; }
}
