using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Query to get all appointments for a specific staff member.
/// </summary>
public sealed record GetAppointmentsByStaffIdQuery(Guid StaffId) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
