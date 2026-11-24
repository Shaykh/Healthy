using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Appointment.Domain.Repositories;

namespace Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;

/// <summary>
/// Handler for updating appointment notes.
/// </summary>
public sealed class UpdateAppointmentNotesCommandHandler(IAppointmentRepository repository, IUnitOfWork unitOfWork) : ICommandHandler<UpdateAppointmentNotesCommand>
{
    public async Task<Result> Handle(UpdateAppointmentNotesCommand request, CancellationToken cancellationToken)
    {
        // Retrieve appointment
        var getResult = await repository.GetByIdAsync(request.AppointmentId, cancellationToken);
        if (getResult.IsFailure)
            return getResult.Error;

        var appointment = getResult.Value;

        // Update notes
        appointment.UpdateNotes(request.Notes);

        // Update appointment
        var updateResult = await repository.UpdateAsync(appointment, cancellationToken);
        if (updateResult.IsFailure)
            return updateResult.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
