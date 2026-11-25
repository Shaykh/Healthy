using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.Validators;

/// <summary>Devise XOF par défaut et rejet des décimales (7.5, AN-03, D19, D20).</summary>
public class XofAmountValidationTests
{
    private readonly CreateInvoiceCommandValidator _createValidator = new();
    private readonly UpdateInvoiceCommandValidator _updateValidator = new();

    [Fact]
    public void GivenNoCurrency_WhenBuildingCommandsAndRequests_ThenCurrencyIsXof()
    {
        new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 10m).Currency.ShouldBe("XOF");
        new UpdateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 10m).Currency.ShouldBe("XOF");
        new CreateInvoiceRequest().Currency.ShouldBe("XOF");
        new UpdateInvoiceRequest().Currency.ShouldBe("XOF");
    }

    [Fact]
    public async Task GivenXofAmountWithDecimals_WhenValidatingCreate_ThenHasAmountError()
    {
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100.5m, "XOF");

        var result = await _createValidator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateInvoiceCommand.Amount));
    }

    [Fact]
    public async Task GivenXofIntegerAmount_WhenValidatingCreate_ThenIsValid()
    {
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100m, "XOF");

        (await _createValidator.ValidateAsync(command)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenUsdAmountWithDecimals_WhenValidatingCreate_ThenIsValid()
    {
        var command = new CreateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100.55m, "USD");

        (await _createValidator.ValidateAsync(command)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenXofAmountWithDecimals_WhenValidatingUpdate_ThenHasAmountError()
    {
        var command = new UpdateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100.5m, "XOF");

        var result = await _updateValidator.ValidateAsync(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateInvoiceCommand.Amount));
    }

    [Fact]
    public async Task GivenUsdAmountWithDecimals_WhenValidatingUpdate_ThenIsValid()
    {
        var command = new UpdateInvoiceCommand(Guid.NewGuid(), InvoiceStatus.Draft, 100.55m, "USD");

        (await _updateValidator.ValidateAsync(command)).IsValid.ShouldBeTrue();
    }
}
