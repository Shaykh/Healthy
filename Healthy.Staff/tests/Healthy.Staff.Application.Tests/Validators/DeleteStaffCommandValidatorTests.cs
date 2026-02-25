using Healthy.Staff.Application.Commands.DeleteStaff;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Validators;

public class DeleteStaffCommandValidatorTests
{
    private readonly DeleteStaffCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyStaffId_WhenValidating_ThenHasError()
    {
        var command = new DeleteStaffCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteStaffCommand.StaffId));
    }

    [Fact]
    public async Task GivenValidStaffId_WhenValidating_ThenNoErrors()
    {
        var command = new DeleteStaffCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
