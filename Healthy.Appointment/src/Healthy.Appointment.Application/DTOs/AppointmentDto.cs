namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Data transfer object for appointment information.
/// </summary>
public sealed record AppointmentDto
{
    public Guid Id { get; init; }
    public Guid PatientId { get; init; }
    public Guid StaffId { get; init; }
    public DateTime StartTime { get; init; }
    public DateTime EndTime { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public string? CancellationReason { get; init; }
}
