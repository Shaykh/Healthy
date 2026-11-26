using Healthy.Billing.Application.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Application.Tests;

/// <summary>Liaison de la section <c>Billing:DraftInvoice</c> et validation (7.5, AN-03).</summary>
public class DraftInvoiceOptionsRegistrationTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddApplicationServices();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void GivenNoSection_WhenResolvingOptions_ThenDefaultsAreXofAndZero()
    {
        using var provider = BuildProvider([]);

        var options = provider.GetRequiredService<IOptions<DraftInvoiceOptions>>().Value;

        options.Currency.ShouldBe("XOF");
        options.DefaultAmount.ShouldBe(0m);
    }

    [Fact]
    public void GivenConfiguredSection_WhenResolvingOptions_ThenValuesAreBound()
    {
        using var provider = BuildProvider(new()
        {
            ["Billing:DraftInvoice:Currency"] = "EUR",
            ["Billing:DraftInvoice:DefaultAmount"] = "12.5"
        });

        var options = provider.GetRequiredService<IOptions<DraftInvoiceOptions>>().Value;

        options.Currency.ShouldBe("EUR");
        options.DefaultAmount.ShouldBe(12.5m);
    }

    [Fact]
    public void GivenXofDefaultAmountWithDecimals_WhenResolvingOptions_ThenValidationFails()
    {
        using var provider = BuildProvider(new()
        {
            ["Billing:DraftInvoice:Currency"] = "XOF",
            ["Billing:DraftInvoice:DefaultAmount"] = "100.5"
        });

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<DraftInvoiceOptions>>().Value);
    }

    [Fact]
    public void GivenInvalidOptions_WhenRunningStartupValidation_ThenValidationFails()
    {
        using var provider = BuildProvider(new() { ["Billing:DraftInvoice:DefaultAmount"] = "-5" });

        var startupValidator = provider.GetRequiredService<IStartupValidator>();

        Should.Throw<OptionsValidationException>(startupValidator.Validate);
    }
}
