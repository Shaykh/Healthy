using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Handler for confirming an appointment.
/// </summary>
public sealed class ConfirmAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher) : ICommandHandler<ConfirmAppointmentCommand>
{
    public async Task<Result> Handle(ConfirmAppointmentCommand request, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var appointment = getResult.Value;

        // Confirm appointment
        var confirmResult = appointment.Confirm();
        if (confirmResult.IsFailure)
            return confirmResult.Error;

        // Update appointment
        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return updateResult.Error;

        // Dispatch domain events
        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();

        return Result.Success();
    }
}
