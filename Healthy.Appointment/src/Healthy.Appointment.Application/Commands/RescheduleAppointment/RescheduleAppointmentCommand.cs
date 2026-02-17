using Healthy.Shared.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>
/// Command to reschedule an appointment.
/// </summary>
public sealed record RescheduleAppointmentCommand(
    Guid AppointmentId,
    DateTime NewStartTime,
    DateTime NewEndTime) : ICommand<Result<AppointmentResponse>>;
