namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Requête de mise à jour des notes d'un rendez-vous.
/// </summary>
public sealed record UpdateAppointmentNotesRequest
{
    public string? Notes { get; init; }
}
