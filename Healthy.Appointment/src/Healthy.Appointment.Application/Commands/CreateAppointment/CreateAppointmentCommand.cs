using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CreateAppointment;

/// <summary>
/// Command to create a new appointment.
/// </summary>
public sealed record CreateAppointmentCommand(
    Guid PatientId,
    Guid StaffId,
    DateTime StartTime,
    DateTime EndTime,
    string? Notes = null) : ICommand<Result<AppointmentDto>>;
