using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Requête d'obtention de tous les rendez-vous d'un membre du personnel.
/// </summary>
public sealed record GetAppointmentsByStaffIdQuery(Guid StaffId) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
