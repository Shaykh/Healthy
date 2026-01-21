using Healthy.Appointment.Application.Common;

namespace Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;

/// <summary>
/// Command to update appointment notes.
/// </summary>
public sealed record UpdateAppointmentNotesCommand(
    Guid AppointmentId,
    string? Notes) : ICommand;
