using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Health;

/// <summary>
/// Liveness et readiness de la Gateway (itération 06, Task 5, 7.6) : <c>/health/live</c> ne dépend d'aucun backend et répond 200 ;
/// <c>/health</c> reste agrégé et <c>/health/ready</c> en est l'alias. Les backends sont absents en test (le <c>/health</c> agrégé répond donc 503).
/// </summary>
public class GatewayHealthEndpointsTests
{
    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
        });

    [Fact]
    public async Task Given_BackendsDown_When_GetHealthLive_Then_Returns200WithoutProbingDependencies()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Healthy");
    }

    [Fact]
    public async Task Given_BackendsDown_When_GetHealthReady_Then_SameAnswerAsAggregatedHealth()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var health = await client.GetAsync("/health");
        var ready = await client.GetAsync("/health/ready");

        health.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        ready.StatusCode.ShouldBe(health.StatusCode);
        using var healthJson = JsonDocument.Parse(await health.Content.ReadAsStringAsync());
        using var readyJson = JsonDocument.Parse(await ready.Content.ReadAsStringAsync());
        readyJson.RootElement.GetProperty("entries").EnumerateObject().Select(e => e.Name).Order()
            .ShouldBe(healthJson.RootElement.GetProperty("entries").EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task Given_AuthorityConfigured_When_AnonymousGetHealthLiveAndReady_Then_NotUnauthorized()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", "http://keycloak.invalid/realms/healthy");
            builder.UseSetting("Authentication:RequireHttpsMetadata", "false");
        });
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var ready = await client.GetAsync("/health/ready");
        ready.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        ready.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }
}
