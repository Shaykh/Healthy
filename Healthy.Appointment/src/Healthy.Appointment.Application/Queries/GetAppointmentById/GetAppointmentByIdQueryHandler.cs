using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Handler for getting an appointment by ID.
/// </summary>
public sealed class GetAppointmentByIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentByIdQuery, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> Handle(GetAppointmentByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<AppointmentResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
