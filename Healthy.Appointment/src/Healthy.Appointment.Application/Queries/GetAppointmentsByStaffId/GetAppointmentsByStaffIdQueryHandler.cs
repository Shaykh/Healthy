using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;

/// <summary>
/// Handler de la requête d'obtention des rendez-vous d'un membre du personnel.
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
