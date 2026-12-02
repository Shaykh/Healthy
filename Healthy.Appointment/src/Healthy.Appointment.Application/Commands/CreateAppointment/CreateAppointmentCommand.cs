using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CreateAppointment;

/// <summary>
/// Commande de création d'un rendez-vous.
/// </summary>
public sealed record CreateAppointmentCommand(
    Guid PatientId,
    Guid StaffId,
    string StaffCode,
    DateTime StartTime,
    DateTime EndTime,
    string? Notes = null) : ICommand<Result<AppointmentResponse>>;
