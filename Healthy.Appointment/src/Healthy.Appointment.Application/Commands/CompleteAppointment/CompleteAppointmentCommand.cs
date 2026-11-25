using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.CompleteAppointment;

/// <summary>
/// Command to complete an appointment.
/// </summary>
public sealed record CompleteAppointmentCommand(Guid AppointmentId) : ICommand;
