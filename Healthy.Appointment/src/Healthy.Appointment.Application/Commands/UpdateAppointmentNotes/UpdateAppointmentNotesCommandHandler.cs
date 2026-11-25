using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;

/// <summary>
/// Handler for updating appointment notes.
/// </summary>
public sealed class UpdateAppointmentNotesCommandHandler(IAppointmentRepository repository, IUnitOfWork unitOfWork) : ICommandHandler<UpdateAppointmentNotesCommand>
{
    public async Task<Result> HandleAsync(UpdateAppointmentNotesCommand command, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var appointment = getResult.Value;

        // Update notes
        appointment.UpdateNotes(command.Notes);

        // Update appointment
        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return updateResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
