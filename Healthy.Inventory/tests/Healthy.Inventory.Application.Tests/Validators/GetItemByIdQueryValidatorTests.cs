using Healthy.Inventory.Application.Queries.GetItemById;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class GetItemByIdQueryValidatorTests
{
    private readonly GetItemByIdQueryValidator _validator = new();

    [Fact]
    public async Task GivenEmptyItemId_WhenValidating_ThenHasError()
    {
        var query = new GetItemByIdQuery(Guid.Empty);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetItemByIdQuery.ItemId));
    }

    [Fact]
    public async Task GivenValidItemId_WhenValidating_ThenNoErrors()
    {
        var query = new GetItemByIdQuery(Guid.NewGuid());

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
