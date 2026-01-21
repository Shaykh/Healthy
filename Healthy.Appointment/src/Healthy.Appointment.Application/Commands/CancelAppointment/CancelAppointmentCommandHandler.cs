using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>
/// Handler for cancelling an appointment.
/// </summary>
public sealed class CancelAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher) : ICommandHandler<CancelAppointmentCommand>
{
    public async Task<Result> Handle(CancelAppointmentCommand request, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var appointment = getResult.Value;

        // Cancel appointment
        var cancelResult = appointment.Cancel(request.Reason);
        if (cancelResult.IsFailure)
            return cancelResult.Error;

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
