using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Domain;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Validators;

public class CreateStaffCommandValidatorTests
{
    private readonly CreateStaffCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyFirstName_WhenValidating_ThenHasError()
    {
        var command = new CreateStaffCommand("", "Doe", StaffType.Medical, "Doctor", "Emergency", null, null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateStaffCommand.FirstName));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new CreateStaffCommand("John", "Doe", StaffType.Medical, "Doctor", "Emergency", null, null, "john@example.com");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenMedicalWithoutDepartment_WhenValidating_ThenHasError()
    {
        var command = new CreateStaffCommand("John", "Doe", StaffType.Medical, "Doctor", null, null, null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateStaffCommand.Department));
    }

    [Fact]
    public async Task GivenInvalidScheduleEntryDayOfWeek_WhenValidating_ThenHasError()
    {
        var command = new CreateStaffCommand(
            "John", "Doe", StaffType.Medical, "Doctor", "Emergency", null,
            [new StaffScheduleEntryDto { DayOfWeek = 7, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) }],
            null, null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task GivenScheduleEntryEndTimeBeforeStartTime_WhenValidating_ThenHasError()
    {
        var command = new CreateStaffCommand(
            "John", "Doe", StaffType.Medical, "Doctor", "Emergency", null,
            [new StaffScheduleEntryDto { DayOfWeek = 1, StartTime = new TimeOnly(17, 0), EndTime = new TimeOnly(9, 0) }],
            null, null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
    }
}
