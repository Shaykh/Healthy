using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Domain;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

public class CreateInvoiceCommandValidatorTests
{
    private readonly CreateInvoiceCommandValidator _validator = new();

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        var command = new CreateInvoiceCommand(
            Guid.Empty,
            InvoiceStatus.Draft,
            100m,
            "USD",
            null,
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateInvoiceCommand.PatientId));
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        var command = new CreateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            100m,
            "USD",
            null,
            null,
            "Consultation");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenNegativeAmount_WhenValidating_ThenHasError()
    {
        var command = new CreateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            -10m,
            "USD",
            null,
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateInvoiceCommand.Amount));
    }

    [Fact]
    public async Task GivenEmptyCurrency_WhenValidating_ThenHasError()
    {
        var command = new CreateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            100m,
            "",
            null,
            null,
            null);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateInvoiceCommand.Currency));
    }

    [Fact]
    public async Task GivenDescriptionOver2000Chars_WhenValidating_ThenHasError()
    {
        var command = new CreateInvoiceCommand(
            Guid.NewGuid(),
            InvoiceStatus.Draft,
            100m,
            "USD",
            null,
            null,
            new string('x', 2001));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateInvoiceCommand.Description));
    }
}
