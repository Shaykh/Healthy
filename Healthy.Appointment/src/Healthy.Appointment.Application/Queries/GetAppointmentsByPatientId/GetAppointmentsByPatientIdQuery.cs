using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;

/// <summary>
/// Query to get all appointments for a specific patient.
/// </summary>
public sealed record GetAppointmentsByPatientIdQuery(Guid PatientId) : IQuery<Result<IEnumerable<AppointmentResponse>>>;
