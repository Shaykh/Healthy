using Healthy.Shared.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;
using StaffScheduleEntry = Healthy.Staff.Domain.StaffScheduleEntry;

namespace Healthy.Staff.Application.Commands.UpdateStaff;

/// <summary>
/// Handler for updating a staff member.
/// </summary>
public sealed class UpdateStaffCommandHandler(
    IStaffRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateStaffCommand, Result<StaffResponse>>
{
    public async Task<Result<StaffResponse>> Handle(UpdateStaffCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.StaffId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<StaffResponse>(getResult.Error);

        var staff = getResult.Value;

        var scheduleEntries = request.Schedule?.Select(s => new StaffScheduleEntry { DayOfWeek = s.DayOfWeek, StartTime = s.StartTime, EndTime = s.EndTime }).ToList();

        var updateResult = staff.Update(
            request.FirstName,
            request.LastName,
            request.StaffType,
            request.Role,
            request.Department,
            request.Specialties,
            scheduleEntries,
            request.Email,
            request.PhoneNumber);

        if (updateResult.IsFailure)
            return Result.Failure<StaffResponse>(updateResult.Error);

        var updateRepoResult = await repository.UpdateAsync(staff, cancellationToken);
        if (updateRepoResult.IsFailure)
            return Result.Failure<StaffResponse>(updateRepoResult.Error);

        await eventDispatcher.DispatchAsync(staff.DomainEvents, cancellationToken);
        staff.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(staff.ToResponse());
    }
}
