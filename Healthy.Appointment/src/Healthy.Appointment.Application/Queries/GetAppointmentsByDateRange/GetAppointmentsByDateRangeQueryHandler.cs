using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Handler for getting appointments by date range with optional filters.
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
