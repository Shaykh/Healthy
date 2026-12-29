using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.SupportListPatientAppointments;

/// <summary>Rendez-vous d'un compte patient pour l'assistance (<c>supportListPatientAppointments</c>, POL-193, D16).</summary>
public sealed record SupportListPatientAppointmentsQuery(Guid PatientId, int Page = 1, int PageSize = 20) : IQuery<Result<PagedSupportAppointmentsResponse>>;
