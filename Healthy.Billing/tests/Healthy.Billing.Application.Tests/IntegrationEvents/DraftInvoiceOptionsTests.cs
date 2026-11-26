using Healthy.Billing.Application.IntegrationEvents;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests.IntegrationEvents;

/// <summary>Option typée du brouillon automatique, validée au démarrage (7.5, AN-03, D19, D20).</summary>
public class DraftInvoiceOptionsTests
{
    private readonly DraftInvoiceOptionsValidator _validator = new();

    [Fact]
    public void GivenDefaults_WhenReading_ThenCurrencyIsXofAndAmountIsZero()
    {
        var options = new DraftInvoiceOptions();

        options.Currency.ShouldBe("XOF");
        options.DefaultAmount.ShouldBe(0m);
        DraftInvoiceOptions.SectionName.ShouldBe("Billing:DraftInvoice");
        _validator.Validate(null, options).Succeeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData("", 0, false)]
    [InlineData("   ", 0, false)]
    [InlineData("TOOLONGCURRENCY", 0, false)]
    [InlineData("XOF", -1, false)]
    [InlineData("XOF", 100.5, false)]
    [InlineData("XOF", 5000, true)]
    [InlineData("USD", 10.5, true)]
    public void GivenOptions_WhenValidating_ThenFollowsCurrencyRules(string currency, double amount, bool expected)
    {
        var options = new DraftInvoiceOptions { Currency = currency, DefaultAmount = (decimal)amount };

        _validator.Validate(null, options).Succeeded.ShouldBe(expected);
    }
}
