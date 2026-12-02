using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>
/// Commande d'annulation d'un rendez-vous.
/// </summary>
public sealed record CancelAppointmentCommand(
    Guid AppointmentId,
    string Reason) : ICommand;
