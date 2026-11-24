using Healthy.Shared.Application.Cqrs;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain.Repositories;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;
using StaffScheduleEntry = Healthy.Staff.Domain.StaffScheduleEntry;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Staff.Application.Commands.CreateStaff;

/// <summary>
/// Handler for creating a new staff member.
/// </summary>
public sealed class CreateStaffCommandHandler(
    IStaffRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateStaffCommand, Result<StaffResponse>>
{
    public async Task<Result<StaffResponse>> HandleAsync(CreateStaffCommand command, CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var nextNumberResult = await repository.GetNextEmployeeNumberInYearAsync(year, cancellationToken);
        if (nextNumberResult.IsFailure)
            return Result.Failure<StaffResponse>(nextNumberResult.Error);

        var employeeNumber = $"EMP-{year}-{nextNumberResult.Value:D5}";

        var scheduleEntries = command.Schedule?.Select(s => new StaffScheduleEntry { DayOfWeek = s.DayOfWeek, StartTime = s.StartTime, EndTime = s.EndTime }).ToList();

        var createResult = StaffAggregate.Create(
            command.FirstName,
            command.LastName,
            employeeNumber,
            command.StaffType,
            command.Role,
            command.Department,
            command.Specialties,
            scheduleEntries,
            command.Email,
            command.PhoneNumber);

        if (createResult.IsFailure)
            return Result.Failure<StaffResponse>(createResult.Error);

        var staff = createResult.Value;

        var existsResult = await repository.ExistsByEmployeeNumberAsync(employeeNumber, null, cancellationToken);
        if (existsResult.IsSuccess && existsResult.Value)
            return Result.Failure<StaffResponse>(Error.Conflict($"Employee number {employeeNumber} already exists."));

        var addResult = await repository.AddAsync(staff, cancellationToken);
        if (addResult.IsFailure)
            return Result.Failure<StaffResponse>(addResult.Error);

        staff = addResult.Value;

        await eventDispatcher.DispatchAsync(staff.DomainEvents, cancellationToken);
        staff.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(staff.ToResponse());
    }
}
