using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>
/// Handler for cancelling an appointment.
/// </summary>
public sealed class CancelAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CancelAppointmentCommand>
{
    public async Task<Result> Handle(CancelAppointmentCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var appointment = getResult.Value;

        var cancelResult = appointment.Cancel(request.Reason);
        if (cancelResult.IsFailure)
            return cancelResult.Error;

        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure(updateResult.Error);

        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
