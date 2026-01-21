using Healthy.Appointment.Application.Common;

namespace Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;

/// <summary>
/// Command to mark an appointment as no-show.
/// </summary>
public sealed record MarkAppointmentAsNoShowCommand(Guid AppointmentId) : ICommand;
