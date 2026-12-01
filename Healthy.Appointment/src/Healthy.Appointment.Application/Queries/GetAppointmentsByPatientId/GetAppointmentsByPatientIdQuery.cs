using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;

/// <summary>
/// Requête d'obtention de tous les rendez-vous d'un patient.
/// </summary>
public sealed record GetAppointmentsByPatientIdQuery(Guid PatientId) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
