using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>
/// Handler de la commande de report d'un rendez-vous.
/// </summary>
public sealed class RescheduleAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>
{
    public async Task<Result<AppointmentResponse>> HandleAsync(RescheduleAppointmentCommand command, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<AppointmentResponse>(getResult.Error);

        var appointment = getResult.Value;

        // Create new appointment time (without past validation for rescheduling)
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(command.NewStartTime, command.NewEndTime);
        if (newAppointmentTimeResult.IsFailure)
            return Result.Failure<AppointmentResponse>(newAppointmentTimeResult.Error);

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
                return Result.Failure<AppointmentResponse>(hasConflictResult.Error);

            if (hasConflictResult.Value)
                return Result.Failure<AppointmentResponse>(Error.Conflict("Appointment time conflicts with existing appointment."));
        }

        // Reschedule appointment
        var rescheduleResult = appointment.Reschedule(newAppointmentTime);
        if (rescheduleResult.IsFailure)
            return Result.Failure<AppointmentResponse>(rescheduleResult.Error);

        // Update appointment
        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure<AppointmentResponse>(updateResult.Error);

        // Dispatch domain events
        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(appointment.ToResponse());
    }
}
