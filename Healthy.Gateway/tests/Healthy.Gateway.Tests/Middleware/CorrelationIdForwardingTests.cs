using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Middleware;

/// <summary>
/// Transmission de <c>X-Correlation-ID</c> au backend (itération 06, Task 13, AN-05) : YARP copie l'en-tête entrant, la transformation
/// doit le <b>remplacer</b> et non en ajouter un second ; le backend doit recevoir une seule valeur.
/// Un vrai backend Kestrel (port libre) renvoie les valeurs reçues.
/// </summary>
public class CorrelationIdForwardingTests
{
    private const string Header = "X-Correlation-ID";

    /// <summary>Démarre un backend qui renvoie, en JSON de lignes, les valeurs de l'en-tête reçues (une par ligne).</summary>
    private static async Task<(WebApplication App, string Address)> StartBackendAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapGet("/api/patients/echo", (HttpContext context) =>
            Results.Text(string.Join("\n", context.Request.Headers[Header].ToArray())));
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, address);
    }

    private static WebApplicationFactory<Program> CreateGateway(string backendAddress) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("ReverseProxy:Clusters:patient-api:Destinations:default:Address", backendAddress);
        });

    [Fact]
    public async Task Given_IncomingCorrelationId_When_ProxyingRequest_Then_BackendReceivesSingleValue()
    {
        var (backend, address) = await StartBackendAsync();
        await using var _ = backend;
        await using var gateway = CreateGateway(address);
        using var client = gateway.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/patients/echo");
        request.Headers.Add(Header, "abc");

        var response = await client.SendAsync(request);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).Split('\n').ShouldBe(["abc"]);
    }

    [Fact]
    public async Task Given_NoIncomingCorrelationId_When_ProxyingRequest_Then_BackendReceivesSingleGeneratedValue()
    {
        var (backend, address) = await StartBackendAsync();
        await using var _ = backend;
        await using var gateway = CreateGateway(address);
        using var client = gateway.CreateClient();

        var response = await client.GetAsync("/api/patients/echo");

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        var values = (await response.Content.ReadAsStringAsync()).Split('\n');
        values.Length.ShouldBe(1);
        values[0].ShouldNotBeNullOrWhiteSpace();
        response.Headers.GetValues(Header).Single().ShouldBe(values[0]);
    }
}
