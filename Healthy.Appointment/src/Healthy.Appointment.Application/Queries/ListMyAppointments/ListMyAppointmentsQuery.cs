using Healthy.Appointment.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListMyAppointments;

/// <summary>Rendez-vous du patient et de ses proches (<c>listMyAppointments</c>) ; <paramref name="Scope"/> vaut <c>upcoming</c> (défaut) ou <c>past</c>.</summary>
public sealed record ListMyAppointmentsQuery(string? Scope, Guid? PatientId, int Page = 1, int PageSize = 20) : IQuery<Result<PagedAppointmentsResponse>>;
