using Healthy.Staff.Application.Queries.GetStaffById;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Validators;

public class GetStaffByIdQueryValidatorTests
{
    private readonly GetStaffByIdQueryValidator _validator = new();

    [Fact]
    public async Task GivenEmptyStaffId_WhenValidating_ThenHasError()
    {
        var query = new GetStaffByIdQuery(Guid.Empty);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetStaffByIdQuery.StaffId));
    }

    [Fact]
    public async Task GivenValidStaffId_WhenValidating_ThenNoErrors()
    {
        var query = new GetStaffByIdQuery(Guid.NewGuid());

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
