using Healthy.Inventory.Application.Commands.UpdateItem;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class UpdateItemCommandValidatorTests
{
    private readonly UpdateItemCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyName_WhenValidating_ThenHasError()
    {
        var command = new UpdateItemCommand(Guid.NewGuid(), "", null, "Supplies", 100, "pieces", 10);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateItemCommand.Name));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdateItemCommand(Guid.NewGuid(), "Bandages", null, "Supplies", 100, "pieces", 10);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
