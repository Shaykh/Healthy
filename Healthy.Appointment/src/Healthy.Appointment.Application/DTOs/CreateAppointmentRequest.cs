namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Requête de création d'un rendez-vous.
/// </summary>
public sealed record CreateAppointmentRequest
{
    public Guid PatientId { get; init; }
    public Guid StaffId { get; init; }
    public DateTime StartTime { get; init; }
    public DateTime EndTime { get; init; }
    public required string StaffCode { get; init; }
    public string? Notes { get; init; }
}
