using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Handler de la commande de suppression d'un membre du personnel.
/// </summary>
public sealed class DeleteStaffCommandHandler(
    IStaffRepository repository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteStaffCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteStaffCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.StaffId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var staff = getResult.Value;
        var deleteResult = await repository.DeleteAsync(staff, cancellationToken);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
