using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;

/// <summary>
/// Handler for getting appointments by date range with optional filters.
/// </summary>
public sealed class GetAppointmentsByDateRangeQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByDateRangeQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> Handle(GetAppointmentsByDateRangeQuery request, CancellationToken cancellationToken)
    {
        // Retrieve appointments by date range
        var result = await repository.GetByDateRangeAsync(request.StartDate, request.EndDate, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(result.Error);

        var appointments = result.Value;

        // Apply optional filters
        if (request.PatientId.HasValue)
        {
            appointments = appointments.Where(a => a.PatientId.Value == request.PatientId.Value);
        }

        if (request.StaffId.HasValue)
        {
            appointments = appointments.Where(a => a.StaffId.Value == request.StaffId.Value);
        }

        return Result.Success(appointments.ToResponse());
    }
}
