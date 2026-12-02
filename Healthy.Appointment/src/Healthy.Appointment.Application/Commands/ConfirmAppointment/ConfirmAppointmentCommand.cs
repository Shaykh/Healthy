using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Commande de confirmation d'un rendez-vous.
/// </summary>
public sealed record ConfirmAppointmentCommand(Guid AppointmentId) : ICommand;
