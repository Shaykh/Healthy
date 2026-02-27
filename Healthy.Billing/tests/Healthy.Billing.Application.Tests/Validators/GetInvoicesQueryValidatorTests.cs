using Healthy.Billing.Application.Queries.GetInvoices;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

public class GetInvoicesQueryValidatorTests
{
    private readonly GetInvoicesQueryValidator _validator = new();

    [Fact]
    public async Task GivenPageZero_WhenValidating_ThenHasError()
    {
        var query = new GetInvoicesQuery(PatientId: null, Status: null, Page: 0, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetInvoicesQuery.Page));
    }

    [Fact]
    public async Task GivenPageSizeZero_WhenValidating_ThenHasError()
    {
        var query = new GetInvoicesQuery(PatientId: null, Status: null, Page: 1, PageSize: 0);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetInvoicesQuery.PageSize));
    }

    [Fact]
    public async Task GivenPageSizeOver100_WhenValidating_ThenHasError()
    {
        var query = new GetInvoicesQuery(PatientId: null, Status: null, Page: 1, PageSize: 101);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetInvoicesQuery.PageSize));
    }

    [Fact]
    public async Task GivenValidQuery_WhenValidating_ThenNoErrors()
    {
        var query = new GetInvoicesQuery(PatientId: null, Status: null, Page: 1, PageSize: 20);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
