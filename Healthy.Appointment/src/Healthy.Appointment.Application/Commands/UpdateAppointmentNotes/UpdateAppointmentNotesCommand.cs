using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;

/// <summary>
/// Commande de mise à jour des notes d'un rendez-vous.
/// </summary>
public sealed record UpdateAppointmentNotesCommand(
    Guid AppointmentId,
    string? Notes) : ICommand;
