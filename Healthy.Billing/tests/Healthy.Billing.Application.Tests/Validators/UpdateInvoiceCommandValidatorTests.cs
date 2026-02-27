using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Domain;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

public class UpdateInvoiceCommandValidatorTests
{
    private readonly UpdateInvoiceCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyInvoiceId_WhenValidating_ThenHasError()
    {
        var command = new UpdateInvoiceCommand(
            Guid.Empty,
            InvoiceStatus.Issued,
            100m,
            "USD",
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateInvoiceCommand.InvoiceId));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new UpdateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Paid,
            150m,
            "EUR",
            DateOnly.FromDateTime(DateTime.UtcNow),
            "Paid in full");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenNegativeAmount_WhenValidating_ThenHasError()
    {
        var command = new UpdateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            -5m,
            "USD",
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateInvoiceCommand.Amount));
    }

    [Fact]
    public async Task GivenEmptyCurrency_WhenValidating_ThenHasError()
    {
        var command = new UpdateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            100m,
            "",
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateInvoiceCommand.Currency));
    }
}
