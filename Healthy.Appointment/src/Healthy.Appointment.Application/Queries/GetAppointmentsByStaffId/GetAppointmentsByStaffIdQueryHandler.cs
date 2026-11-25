using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Handler for getting appointments by staff ID.
/// </summary>
public sealed class GetAppointmentsByStaffIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByStaffIdQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> HandleAsync(GetAppointmentsByStaffIdQuery query, CancellationToken cancellationToken)
    {
        // Create StaffId value object
        var staffIdResult = StaffId.Create(query.StaffId);
        if (staffIdResult.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(staffIdResult.Error);

        var staffId = staffIdResult.Value;

        // Retrieve appointments
        var result = await repository.GetByStaffIdAsync(staffId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
