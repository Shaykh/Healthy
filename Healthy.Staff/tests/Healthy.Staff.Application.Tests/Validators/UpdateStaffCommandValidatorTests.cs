using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Domain;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Validators;

public class UpdateStaffCommandValidatorTests
{
    private readonly UpdateStaffCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyStaffId_WhenValidating_ThenHasError()
    {
        var command = new UpdateStaffCommand(Guid.Empty, "John", "Doe", StaffType.Medical, "Doctor", "Emergency");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateStaffCommand.StaffId));
    }

    [Fact]
    public async Task GivenEmptyFirstName_WhenValidating_ThenHasError()
    {
        var command = new UpdateStaffCommand(Guid.NewGuid(), "", "Doe", StaffType.Medical, "Doctor", "Emergency");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateStaffCommand.FirstName));
    }

    [Fact]
    public async Task GivenMedicalWithoutDepartment_WhenValidating_ThenHasError()
    {
        var command = new UpdateStaffCommand(Guid.NewGuid(), "John", "Doe", StaffType.Medical, "Doctor", null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateStaffCommand.Department));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdateStaffCommand(Guid.NewGuid(), "John", "Doe", StaffType.Medical, "Doctor", "Emergency", null, null, "john@example.com", null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
