using Healthy.Appointment.Application.Common;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>
/// Command to cancel an appointment.
/// </summary>
public sealed record CancelAppointmentCommand(
    Guid AppointmentId,
    string Reason) : ICommand;
