using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Requête d'obtention des rendez-vous d'une plage de dates, avec des filtres facultatifs.
/// </summary>
public sealed record GetAppointmentsByDateRangeQuery(
    DateTime StartDate,
    DateTime EndDate,
    Guid? PatientId = null,
    Guid? StaffId = null) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
