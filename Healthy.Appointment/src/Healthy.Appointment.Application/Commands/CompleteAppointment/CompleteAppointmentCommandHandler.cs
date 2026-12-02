using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.CompleteAppointment;

/// <summary>
/// Handler de la commande de clôture d'un rendez-vous.
/// </summary>
public sealed class CompleteAppointmentCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CompleteAppointmentCommand>
{
    public async Task<Result> HandleAsync(CompleteAppointmentCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var appointment = getResult.Value;

        var completeResult = appointment.Complete();
        if (completeResult.IsFailure)
            return completeResult.Error;

        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure(updateResult.Error);

        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
