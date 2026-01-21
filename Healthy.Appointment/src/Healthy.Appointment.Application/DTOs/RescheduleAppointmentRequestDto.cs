namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Request DTO for rescheduling an appointment.
/// </summary>
public sealed record RescheduleAppointmentRequestDto
{
    public DateTime NewStartTime { get; init; }
    public DateTime NewEndTime { get; init; }
}
