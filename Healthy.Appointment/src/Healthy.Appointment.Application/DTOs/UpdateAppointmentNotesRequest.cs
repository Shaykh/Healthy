namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Request for updating appointment notes.
/// </summary>
public sealed record UpdateAppointmentNotesRequest
{
    public string? Notes { get; init; }
}
