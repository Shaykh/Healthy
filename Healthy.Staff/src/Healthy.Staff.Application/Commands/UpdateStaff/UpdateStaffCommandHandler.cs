using Healthy.Shared.Application.Cqrs;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;
using StaffScheduleEntry = Healthy.Staff.Domain.StaffScheduleEntry;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Staff.Application.Commands.UpdateStaff;

/// <summary>
/// Handler for updating a staff member.
/// </summary>
public sealed class UpdateStaffCommandHandler(
    IStaffRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateStaffCommand, Result<StaffResponse>>
{
    public async Task<Result<StaffResponse>> HandleAsync(UpdateStaffCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.StaffId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<StaffResponse>(getResult.Error);

        var staff = getResult.Value;

        var scheduleEntries = command.Schedule?.Select(s => new StaffScheduleEntry { DayOfWeek = s.DayOfWeek, StartTime = s.StartTime, EndTime = s.EndTime }).ToList();

        var updateResult = staff.Update(
            command.FirstName,
            command.LastName,
            command.StaffType,
            command.Role,
            command.Department,
            command.Specialties,
            scheduleEntries,
            command.Email,
            command.PhoneNumber);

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
