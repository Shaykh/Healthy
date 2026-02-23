using Healthy.Inventory.Application.Commands.AdjustItemQuantity;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class AdjustItemQuantityCommandValidatorTests
{
    private readonly AdjustItemQuantityCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyItemId_WhenValidating_ThenHasError()
    {
        var command = new AdjustItemQuantityCommand(Guid.Empty, 10);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdjustItemQuantityCommand.ItemId));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new AdjustItemQuantityCommand(Guid.NewGuid(), 10);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
