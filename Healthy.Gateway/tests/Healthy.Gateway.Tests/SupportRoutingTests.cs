using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests;

/// <summary>
/// RCT-12-21 (S3) : les routes <c>/api/v1/support/...</c> sont partagées entre deux services. Deux vrais backends (Kestrel, port libre) répondent chacun leur nom :
/// <c>/api/v1/support/professionals</c> doit atteindre Staff, <c>/api/v1/support/establishments</c> Directory, quel que soit l'ordre des routes déclarées.
/// </summary>
public class SupportRoutingTests
{
    private static async Task<(WebApplication App, string Address)> StartBackendAsync(string name)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapFallback(() => Results.Text(name));
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, address);
    }

    [Theory]
    [InlineData("/api/v1/support/professionals?email=a@b.c", "staff")]
    [InlineData("/api/v1/support/establishments?ids=3f2b8c1e-0000-4000-8000-000000000001", "directory")]
    public async Task Given_SupportPath_When_Proxying_Then_TheOwningServiceAnswers(string path, string expectedBackend)
    {
        var (staff, staffAddress) = await StartBackendAsync("staff");
        await using var _staff = staff;
        var (directory, directoryAddress) = await StartBackendAsync("directory");
        await using var _directory = directory;
        await using var gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("ReverseProxy:Clusters:staff-api:Destinations:default:Address", staffAddress);
            builder.UseSetting("ReverseProxy:Clusters:directory-api:Destinations:default:Address", directoryAddress);
        });
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).ShouldBe(expectedBackend);
    }
}
