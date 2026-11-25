using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Handler for confirming an appointment.
/// </summary>
public sealed class ConfirmAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<ConfirmAppointmentCommand>
{
    public async Task<Result> HandleAsync(ConfirmAppointmentCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var appointment = getResult.Value;

        var confirmResult = appointment.Confirm();
        if (confirmResult.IsFailure)
            return confirmResult.Error;

        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure(updateResult.Error);

        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
