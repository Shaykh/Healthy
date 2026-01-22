namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Request for rescheduling an appointment.
/// </summary>
public sealed record RescheduleAppointmentRequest
{
    public DateTime NewStartTime { get; init; }
    public DateTime NewEndTime { get; init; }
}
