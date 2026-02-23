using Healthy.Inventory.Application.Commands.DeleteItem;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class DeleteItemCommandValidatorTests
{
    private readonly DeleteItemCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyItemId_WhenValidating_ThenHasError()
    {
        var command = new DeleteItemCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteItemCommand.ItemId));
    }

    [Fact]
    public async Task GivenValidItemId_WhenValidating_ThenNoErrors()
    {
        var command = new DeleteItemCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
