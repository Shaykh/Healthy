using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Query to get an appointment by its ID.
/// </summary>
public sealed record GetAppointmentByIdQuery(Guid AppointmentId) : IQuery<Result<AppointmentResponse>>;
