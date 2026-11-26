using Healthy.Billing.Domain;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Domain.Tests;

/// <summary>Devise par défaut XOF et règle de précision des montants (7.5, AN-03, D19, D20).</summary>
public class MonetaryRulesTests
{
    [Fact]
    public void GivenNoCurrency_WhenCreatingInvoice_ThenCurrencyIsXof()
    {
        var result = InvoiceAggregate.Create(Guid.NewGuid(), "INV-2026-00001", InvoiceStatus.Draft, 100m);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Currency.ShouldBe("XOF");
    }

    [Theory]
    [InlineData("XOF", 100.5, false)]
    [InlineData("xof", 0.01, false)]
    [InlineData("XOF", 100, true)]
    [InlineData("XOF", 100.00, true)]
    [InlineData("XOF", 0, true)]
    [InlineData("USD", 100.55, true)]
    [InlineData("EUR", 100.5, true)]
    public void GivenAmountAndCurrency_WhenCheckingPrecision_ThenXofRejectsDecimalsOnly(string currency, double amount, bool expected)
    {
        MonetaryRules.HasValidPrecision((decimal)amount, currency).ShouldBe(expected);
    }

    [Fact]
    public void GivenXofAmountWithDecimals_WhenCreatingInvoice_ThenFailsWithValidationError()
    {
        var result = InvoiceAggregate.Create(Guid.NewGuid(), "INV-2026-00001", InvoiceStatus.Draft, 100.5m, "XOF");

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void GivenXofAmountWithDecimals_WhenUpdatingInvoice_ThenFailsWithValidationError()
    {
        var invoice = InvoiceAggregate.Create(Guid.NewGuid(), "INV-2026-00001", InvoiceStatus.Draft, 100m, "XOF").Value;

        var result = invoice.Update(InvoiceStatus.Draft, 100.5m, "XOF", null, null);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void GivenUsdAmountWithDecimals_WhenCreatingInvoice_ThenSucceeds()
    {
        var result = InvoiceAggregate.Create(Guid.NewGuid(), "INV-2026-00001", InvoiceStatus.Draft, 100.55m, "USD");

        result.IsSuccess.ShouldBeTrue();
    }
}
