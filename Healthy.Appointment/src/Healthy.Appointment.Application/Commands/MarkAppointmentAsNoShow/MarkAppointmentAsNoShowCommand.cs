using Healthy.Shared.Application.Cqrs;

namespace Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;

/// <summary>
/// Commande de déclaration d'absence (no-show) d'un rendez-vous.
/// </summary>
public sealed record MarkAppointmentAsNoShowCommand(Guid AppointmentId) : ICommand;
