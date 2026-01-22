using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Handler for getting appointments by staff ID.
/// </summary>
public sealed class GetAppointmentsByStaffIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByStaffIdQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> Handle(GetAppointmentsByStaffIdQuery request, CancellationToken cancellationToken)
    {
        // Create StaffId value object
        var staffIdResult = StaffId.Create(request.StaffId);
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
