using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Commands.CreateAppointment;

/// <summary>
/// Handler de la commande de création d'un rendez-vous.
/// </summary>
public sealed class CreateAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateAppointmentCommand, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(CreateAppointmentCommand command, CancellationToken cancellationToken)
    {
        // Create value objects
        var patientIdResult = PatientId.Create(command.PatientId);
        if (patientIdResult.IsFailure)
            return Result.Failure<AppointmentResponse>(patientIdResult.Error);

        var staffIdResult = StaffId.Create(command.StaffId);
        if (staffIdResult.IsFailure)
            return Result.Failure<AppointmentResponse>(staffIdResult.Error);

        var appointmentTimeResult = AppointmentTime.Create(command.StartTime, command.EndTime);
        if (appointmentTimeResult.IsFailure)
            return Result.Failure<AppointmentResponse>(appointmentTimeResult.Error);

        var patientId = patientIdResult.Value;
        var staffId = staffIdResult.Value;
        var appointmentTime = appointmentTimeResult.Value;

        // Create conflict checker function
        async Task<Result<bool>> conflictChecker(StaffId sid, AppointmentTime time)
        {
            var hasConflictResult = await repository.HasOverlappingAppointmentAsync(sid, time, null, cancellationToken);
            return hasConflictResult;
        }

        // Create appointment without code (code will be generated atomically during save)
        var createResult = await AppointmentAggregate.CreateAsync(
            patientId,
            staffId,
            appointmentTime,
            code: "", // Code will be generated atomically in the repository
            conflictChecker: conflictChecker,
            command.Notes);

        if (createResult.IsFailure)
            return Result.Failure<AppointmentResponse>(createResult.Error);

        var appointment = createResult.Value;

        // Save appointment with atomic code generation
        var saveResult = await repository.AddWithCodeGenerationAsync(
            appointment,
            command.StaffCode,
            command.StartTime,
            cancellationToken);

        if (saveResult.IsFailure)
            return Result.Failure<AppointmentResponse>(saveResult.Error);

        appointment = saveResult.Value;

        // Dispatch domain events
        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(appointment.ToResponse());
    }
}
