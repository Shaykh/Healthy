using Healthy.Staff.Application.Queries.GetStaff;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Validators;

public class GetStaffQueryValidatorTests
{
    private readonly GetStaffQueryValidator _validator = new();

    [Fact]
    public async Task GivenPageZero_WhenValidating_ThenHasError()
    {
        var query = new GetStaffQuery(Page: 0, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetStaffQuery.Page));
    }

    [Fact]
    public async Task GivenPageSizeZero_WhenValidating_ThenHasError()
    {
        var query = new GetStaffQuery(Page: 1, PageSize: 0);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetStaffQuery.PageSize));
    }

    [Fact]
    public async Task GivenPageSizeOver100_WhenValidating_ThenHasError()
    {
        var query = new GetStaffQuery(Page: 1, PageSize: 101);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetStaffQuery.PageSize));
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        var query = new GetStaffQuery(Page: 1, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
