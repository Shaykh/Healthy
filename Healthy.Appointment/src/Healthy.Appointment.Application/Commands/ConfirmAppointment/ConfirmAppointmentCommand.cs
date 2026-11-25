using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Command to confirm an appointment.
/// </summary>
public sealed record ConfirmAppointmentCommand(Guid AppointmentId) : ICommand;
