namespace Healthy.Appointment.Application.DTOs;

/// <summary>
/// Requête de report d'un rendez-vous.
/// </summary>
public sealed record RescheduleAppointmentRequest
{
    public DateTime NewStartTime { get; init; }
    public DateTime NewEndTime { get; init; }
}
