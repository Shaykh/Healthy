using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;
using Yarp.ReverseProxy.Configuration;

namespace Healthy.Gateway.Tests;

/// <summary>La page de paiement du simulateur n'est atteignable que si <c>SimulatorCheckout:Enabled</c> le demande (désactivé par défaut).</summary>
public class SimulatorCheckoutRoutingTests
{
    private static WebApplicationFactory<Program> Gateway(bool? enabled, string? paymentAddress = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            if (enabled is { } value)
                builder.UseSetting("SimulatorCheckout:Enabled", value ? "true" : "false");
            if (paymentAddress is not null)
                builder.UseSetting("ReverseProxy:Clusters:payment-api:Destinations:default:Address", paymentAddress);
        });

    private static IReadOnlyList<RouteConfig> CheckoutRoutes(WebApplicationFactory<Program> gateway) =>
        gateway.Services.GetRequiredService<IProxyConfigProvider>().GetConfig().Routes
            .Where(route => route.Match.Path!.StartsWith("/simulator", StringComparison.OrdinalIgnoreCase)).ToList();

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Given_TheFlagAbsentOrOff_When_Requesting_Then_NoRouteExists(bool? enabled)
    {
        await using var gateway = Gateway(enabled);
        using var client = gateway.CreateClient();

        CheckoutRoutes(gateway).ShouldBeEmpty();
        (await client.GetAsync("/simulator/checkout/SIM-x")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_TheFlagOn_When_Requesting_Then_OnlyTheAnonymousGetReachesPayment()
    {
        var backend = WebApplication.CreateBuilder();
        backend.WebHost.UseUrls("http://127.0.0.1:0");
        await using var payment = backend.Build();
        payment.MapFallback(() => Results.Text("payment"));
        await payment.StartAsync();
        var address = payment.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        await using var gateway = Gateway(true, address);
        using var client = gateway.CreateClient();

        var route = CheckoutRoutes(gateway).ShouldHaveSingleItem();
        route.Match.Path.ShouldBe("/simulator/checkout/{reference}");
        route.Match.Methods.ShouldBe(["GET"]);
        route.AuthorizationPolicy.ShouldBe("anonymous");
        (await client.GetStringAsync("/simulator/checkout/SIM-x")).ShouldBe("payment");
        (await client.PostAsync("/simulator/checkout/SIM-x", null)).IsSuccessStatusCode.ShouldBeFalse();
        (await client.GetAsync("/simulator/other")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
