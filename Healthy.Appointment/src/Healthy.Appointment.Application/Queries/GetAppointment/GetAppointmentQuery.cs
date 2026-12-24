using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointment;

/// <summary>Un rendez-vous par identifiant (<c>getAppointment</c>).</summary>
public sealed record GetAppointmentQuery(Guid AppointmentId) : IQuery<Result<AppointmentResponse>>;
