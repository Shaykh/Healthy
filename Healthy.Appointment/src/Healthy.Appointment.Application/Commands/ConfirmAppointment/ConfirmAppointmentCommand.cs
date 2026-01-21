using Healthy.Appointment.Application.Common;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Command to confirm an appointment.
/// </summary>
public sealed record ConfirmAppointmentCommand(Guid AppointmentId) : ICommand;
