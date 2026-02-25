using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Commands.DeleteStaff;

/// <summary>
/// Handler for deleting a staff member.
/// </summary>
public sealed class DeleteStaffCommandHandler(IStaffRepository repository) : ICommandHandler<DeleteStaffCommand, Result>
{
    public async Task<Result> Handle(DeleteStaffCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.StaffId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var staff = getResult.Value;
        var deleteResult = await repository.DeleteAsync(staff, cancellationToken);

        return deleteResult;
    }
}
