using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>
/// Handler for rescheduling an appointment.
/// </summary>
public sealed class RescheduleAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher) : ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentDto>>
{
    public async Task<Result<AppointmentDto>> Handle(RescheduleAppointmentCommand request, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<AppointmentDto>(getResult.Error);

        var appointment = getResult.Value;

        // Create new appointment time (without past validation for rescheduling)
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(request.NewStartTime, request.NewEndTime);
        if (newAppointmentTimeResult.IsFailure)
            return Result.Failure<AppointmentDto>(newAppointmentTimeResult.Error);

        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Optionally check for conflicts if rescheduling to a different time
        if (newAppointmentTime != appointment.AppointmentTime)
        {
            var hasConflictResult = await repository.HasOverlappingAppointmentAsync(
                appointment.StaffId,
                newAppointmentTime,
                appointment.Id,
                cancellationToken);

            if (hasConflictResult.IsFailure)
                return Result.Failure<AppointmentDto>(hasConflictResult.Error);

            if (hasConflictResult.Value)
                return Result.Failure<AppointmentDto>(Error.Conflict("Appointment time conflicts with existing appointment."));
        }

        // Reschedule appointment
        var rescheduleResult = appointment.Reschedule(newAppointmentTime);
        if (rescheduleResult.IsFailure)
            return Result.Failure<AppointmentDto>(rescheduleResult.Error);

        // Update appointment
        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure<AppointmentDto>(updateResult.Error);

        // Dispatch domain events
        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();

        // Map to DTO and return
        return Result.Success(appointment.ToDto());
    }
}
