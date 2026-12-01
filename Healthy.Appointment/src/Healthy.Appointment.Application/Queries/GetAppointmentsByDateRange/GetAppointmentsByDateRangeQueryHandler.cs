using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Handler de la requête d'obtention des rendez-vous d'une plage de dates, avec des filtres facultatifs.
/// </summary>
public sealed class GetAppointmentsByDateRangeQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByDateRangeQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> HandleAsync(GetAppointmentsByDateRangeQuery query, CancellationToken cancellationToken)
    {
        // Retrieve appointments by date range
        var result = await repository.GetByDateRangeAsync(query.StartDate, query.EndDate, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(result.Error);

        var appointments = result.Value;

        // Apply optional filters
        if (query.PatientId.HasValue)
        {
            appointments = appointments.Where(a => a.PatientId.Value == query.PatientId.Value);
        }

        if (query.StaffId.HasValue)
        {
            appointments = appointments.Where(a => a.StaffId.Value == query.StaffId.Value);
        }

        return Result.Success(appointments.ToResponse());
    }
}
