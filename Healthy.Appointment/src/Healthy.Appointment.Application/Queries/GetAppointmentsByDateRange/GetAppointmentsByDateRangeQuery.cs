using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Query to get appointments within a date range with optional filters.
/// </summary>
public sealed record GetAppointmentsByDateRangeQuery(
    DateTime StartDate,
    DateTime EndDate,
    Guid? PatientId = null,
    Guid? StaffId = null) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
