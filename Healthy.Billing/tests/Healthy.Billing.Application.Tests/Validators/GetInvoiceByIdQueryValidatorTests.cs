using Healthy.Billing.Application.Queries.GetInvoiceById;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

public class GetInvoiceByIdQueryValidatorTests
{
    private readonly GetInvoiceByIdQueryValidator _validator = new();

    [Fact]
    public async Task GivenEmptyInvoiceId_WhenValidating_ThenHasError()
    {
        var query = new GetInvoiceByIdQuery(Guid.Empty);

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GetInvoiceByIdQuery.InvoiceId));
    }

    [Fact]
    public async Task GivenValidInvoiceId_WhenValidating_ThenNoErrors()
    {
        var query = new GetInvoiceByIdQuery(Guid.NewGuid());

        var result = await _validator.ValidateAsync(query);

        result.IsValid.ShouldBeTrue();
    }
}
