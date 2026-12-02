using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.CompleteAppointment;

/// <summary>
/// Commande de clôture d'un rendez-vous.
/// </summary>
public sealed record CompleteAppointmentCommand(Guid AppointmentId) : ICommand;
