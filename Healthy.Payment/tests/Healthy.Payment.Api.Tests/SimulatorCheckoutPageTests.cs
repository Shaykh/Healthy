using System.Net;
using Healthy.Payment.Api;
using Healthy.Shared.Testing.Contracts;
using Microsoft.Extensions.Configuration;
using Shouldly;
using Xunit;

namespace Healthy.Payment.Api.Tests;

/// <summary>Page de paiement du simulateur : statique, sans saisie ni donnée, hors contrat, servie seulement quand le simulateur est actif.</summary>
public class SimulatorCheckoutPageTests
{
    private const string Reference = "SIM-0-1798000000000-15000-0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Given_TheSimulator_When_OpeningTheCheckoutPage_Then_AStaticPageWithoutInputScriptOrData()
    {
        using var host = new ContractCoverageHost<Program>();
        using var client = host.CreateClient();

        var response = await client.GetAsync($"/simulator/checkout/{Reference}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("default-src 'none'");
        var page = await response.Content.ReadAsStringAsync();
        page.ShouldContain("Simulation");
        foreach (var forbidden in new[] { "<input", "<form", "<script", "<select", "<textarea", "<button", "SIM-", "15000", "0123456789abcdef" })
            page.ShouldNotContain(forbidden, Case.Insensitive);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("SIM-9-1-1-0123456789abcdef0123456789abcdef")]
    [InlineData("SIM-0-1798000000000-15000-0123456789abcdef0123456789abcdef%3Cscript%3E")]
    public async Task Given_AnInvalidReference_When_OpeningTheCheckoutPage_Then_NotFound(string reference)
    {
        using var host = new ContractCoverageHost<Program>();
        using var client = host.CreateClient();

        var response = await client.GetAsync($"/simulator/checkout/{reference}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("script");
    }

    [Theory]
    [InlineData("Simulator", false, true)]
    [InlineData("simulator", false, true)]
    [InlineData("Simulator", true, false)] // jamais en Production
    [InlineData("Aggregator", false, false)]
    [InlineData(null, false, false)]
    public void Given_TheProviderAndTheEnvironment_When_Deciding_Then_OnlyAnActiveSimulatorServesThePage(string? provider, bool production, bool served)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payment:Provider"] = provider }).Build();

        SimulatorCheckoutPage.IsServed(configuration, production).ShouldBe(served);
    }
}
