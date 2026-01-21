namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Request DTO for creating a new appointment.
/// </summary>
public sealed record CreateAppointmentRequestDto
{
    public Guid PatientId { get; init; }
    public Guid StaffId { get; init; }
    public DateTime StartTime { get; init; }
    public DateTime EndTime { get; init; }
    public string? Notes { get; init; }
}
