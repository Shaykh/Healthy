using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;

/// <summary>
/// Handler for getting appointments by patient ID.
/// </summary>
public sealed class GetAppointmentsByPatientIdQueryHandler(IAppointmentRepository repository) : IQueryHandler<GetAppointmentsByPatientIdQuery, Result<IEnumerable<AppointmentResponse>>>
{
    public async Task<Result<IEnumerable<AppointmentResponse>>> Handle(GetAppointmentsByPatientIdQuery request, CancellationToken cancellationToken)
    {
        // Create PatientId value object
        var patientIdResult = PatientId.Create(request.PatientId);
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
