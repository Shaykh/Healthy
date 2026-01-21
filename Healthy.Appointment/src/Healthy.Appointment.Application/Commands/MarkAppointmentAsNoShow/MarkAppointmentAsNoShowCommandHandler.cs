using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;

/// <summary>
/// Handler for marking an appointment as no-show.
/// </summary>
public sealed class MarkAppointmentAsNoShowCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher) : ICommandHandler<MarkAppointmentAsNoShowCommand>
{
    public async Task<Result> Handle(MarkAppointmentAsNoShowCommand request, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var appointment = getResult.Value;

        // Mark as no-show
        var noShowResult = appointment.MarkAsNoShow();
        if (noShowResult.IsFailure)
            return noShowResult.Error;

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
