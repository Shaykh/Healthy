using Healthy.Billing.Application.Commands.DeleteInvoice;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

public class DeleteInvoiceCommandValidatorTests
{
    private readonly DeleteInvoiceCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyInvoiceId_WhenValidating_ThenHasError()
    {
        var command = new DeleteInvoiceCommand(Guid.Empty);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteInvoiceCommand.InvoiceId));
    }

    [Fact]
    public async Task GivenValidInvoiceId_WhenValidating_ThenNoErrors()
    {
        var command = new DeleteInvoiceCommand(Guid.NewGuid());

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }
}
