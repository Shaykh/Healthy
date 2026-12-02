using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Handler de la requête d'obtention d'un rendez-vous par son identifiant.
/// </summary>
public sealed class GetAppointmentByIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentByIdQuery, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(GetAppointmentByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.AppointmentId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<AppointmentResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
