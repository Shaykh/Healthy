using Healthy.Inventory.Application.Commands.CreateItem;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class CreateItemCommandValidatorTests
{
    private readonly CreateItemCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyItemCode_WhenValidating_ThenHasValidationError()
    {
        var command = new CreateItemCommand("", "Name", null, "Category", 0, "pieces", 0);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateItemCommand.ItemCode));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new CreateItemCommand("MED-001", "Bandages", null, "Supplies", 100, "pieces", 10);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenNegativeQuantity_WhenValidating_ThenHasValidationError()
    {
        var command = new CreateItemCommand("MED-001", "Name", null, "Category", -1, "pieces", 0);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateItemCommand.Quantity));
    }
}
