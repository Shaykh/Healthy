using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;

/// <summary>
/// Handler de la commande de déclaration d'absence (no-show) d'un rendez-vous.
/// </summary>
public sealed class MarkAppointmentAsNoShowCommandHandler(
    IAppointmentRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<MarkAppointmentAsNoShowCommand>
{
    public async Task<Result> HandleAsync(MarkAppointmentAsNoShowCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var appointment = getResult.Value;

        var noShowResult = appointment.MarkAsNoShow();
        if (noShowResult.IsFailure)
            return noShowResult.Error;

        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return Result.Failure(updateResult.Error);

        await eventDispatcher.DispatchAsync(appointment.DomainEvents, cancellationToken);
        appointment.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
