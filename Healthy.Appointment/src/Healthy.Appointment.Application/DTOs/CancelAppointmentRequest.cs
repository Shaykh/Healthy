namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Request for canceling an appointment.
/// </summary>
public sealed record CancelAppointmentRequest
{
    public string Reason { get; init; } = string.Empty;
}
