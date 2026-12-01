namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Requête d'annulation d'un rendez-vous.
/// </summary>
public sealed record CancelAppointmentRequest
{
    public string Reason { get; init; } = string.Empty;
}
