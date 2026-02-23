using Healthy.Inventory.Application.Queries.GetItems;
using Shouldly;

namespace Healthy.Inventory.Application.Tests.Validators;

public class GetItemsQueryValidatorTests
{
    private readonly GetItemsQueryValidator _validator = new();

    [Fact]
    public async Task GivenPageLessThanOne_WhenValidating_ThenHasError()
    {
        var query = new GetItemsQuery(Page: 0, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetItemsQuery.Page));
    }

    [Fact]
    public async Task GivenPageSizeOutOfRange_WhenValidating_ThenHasError()
    {
        var query = new GetItemsQuery(Page: 1, PageSize: 101);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetItemsQuery.PageSize));
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        var query = new GetItemsQuery(Page: 1, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
