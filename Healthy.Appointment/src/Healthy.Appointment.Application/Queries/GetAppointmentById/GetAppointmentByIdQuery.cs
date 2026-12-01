using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Requête d'obtention d'un rendez-vous par son identifiant.
/// </summary>
public sealed record GetAppointmentByIdQuery(Guid AppointmentId) : IQuery<Result<AppointmentResponse>>;
