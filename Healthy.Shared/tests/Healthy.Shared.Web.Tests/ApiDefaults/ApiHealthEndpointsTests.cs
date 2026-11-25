using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Web.Tests.ApiDefaults;

/// <summary>
/// Liveness et readiness des API (itération 06, Task 5, 7.6) : <c>/health/live</c> ne sonde aucune dépendance (200 même si une sonde
/// est en échec) ; <c>/health</c> et son alias <c>/health/ready</c> exécutent toutes les sondes.
/// </summary>
public sealed class ApiHealthEndpointsTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(bool unhealthyDependency)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowAnyOrigin"] = "true" });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddHealthChecks()
            .AddCheck("dependency", () => unhealthyDependency ? HealthCheckResult.Unhealthy("down") : HealthCheckResult.Healthy());
        var app = builder.Build();
        app.UseSharedApiDefaults();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    [Fact]
    public async Task Given_DependencyDown_When_GetHealthLive_Then_Returns200()
    {
        var (app, client) = await StartAsync(unhealthyDependency: true);
        await using var _ = app;
        using var __ = client;

        var response = await client.GetAsync("/health/live");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_DependencyDown_When_GetHealthAndReady_Then_BothReturn503()
    {
        var (app, client) = await StartAsync(unhealthyDependency: true);
        await using var _ = app;
        using var __ = client;

        (await client.GetAsync("/health")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await client.GetAsync("/health/ready")).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Given_DependenciesHealthy_When_GetHealthAndReady_Then_BothReturn200()
    {
        var (app, client) = await StartAsync(unhealthyDependency: false);
        await using var _ = app;
        using var __ = client;

        (await client.GetAsync("/health")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
