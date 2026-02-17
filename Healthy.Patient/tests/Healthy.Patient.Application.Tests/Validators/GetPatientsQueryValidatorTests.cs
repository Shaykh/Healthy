using Healthy.Patient.Application.Queries.GetPatients;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Validators;

public class GetPatientsQueryValidatorTests
{
    private readonly GetPatientsQueryValidator _validator;

    public GetPatientsQueryValidatorTests()
    {
        _validator = new GetPatientsQueryValidator();
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        var query = new GetPatientsQuery(Search: null, Page: 1, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenPageZero_WhenValidating_ThenHasError()
    {
        var query = new GetPatientsQuery(Page: 0, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetPatientsQuery.Page));
    }

    [Fact]
    public async Task GivenPageSizeZero_WhenValidating_ThenHasError()
    {
        var query = new GetPatientsQuery(Page: 1, PageSize: 0);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetPatientsQuery.PageSize));
    }

    [Fact]
    public async Task GivenPageSizeOver100_WhenValidating_ThenHasError()
    {
        var query = new GetPatientsQuery(Page: 1, PageSize: 101);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetPatientsQuery.PageSize));
    }
}
