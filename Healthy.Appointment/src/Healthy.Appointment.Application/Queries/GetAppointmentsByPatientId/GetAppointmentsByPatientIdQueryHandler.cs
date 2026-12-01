using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;

/// <summary>
/// Handler de la requête d'obtention des rendez-vous d'un patient.
/// </summary>
public sealed class GetAppointmentsByPatientIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByPatientIdQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> HandleAsync(GetAppointmentsByPatientIdQuery query, CancellationToken cancellationToken)
    {
        // Create PatientId value object
        var patientIdResult = PatientId.Create(query.PatientId);
        if (patientIdResult.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(patientIdResult.Error);

        var patientId = patientIdResult.Value;

        // Retrieve appointments
        var result = await repository.GetByPatientIdAsync(patientId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<IEnumerable<AppointmentResponse>>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
