using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Shared.Web.Tests.ApiDefaults;

/// <summary>
/// Documentation Swagger (itération 08, D12) : le document OpenAPI d'une API en environnement Development reprend les
/// commentaires XML <c>///</c> des assemblies <c>Healthy.*</c> (<c>IncludeXmlComments</c> dans <c>AddSharedApiDefaults</c>).
/// </summary>
public sealed class ApiSwaggerDocumentationTests
{
    private const string ProbeSummary = "Renvoie la sonde de documentation Swagger.";

    [Fact]
    public async Task Given_DevelopmentApi_When_GetSwaggerDocument_Then_ContainsControllerActionSummary()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:AllowAnyOrigin"] = "true" });
        builder.AddSharedApiDefaults("Test API");
        builder.Services.AddControllers().AddApplicationPart(typeof(SwaggerProbeController).Assembly);
        builder.Services.AddHealthChecks();
        await using var app = builder.Build();
        app.UseSharedApiDefaults();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        using var client = new HttpClient { BaseAddress = new Uri(address) };

        var document = await client.GetStringAsync("/swagger/v1/swagger.json");

        document.ShouldContain(ProbeSummary);
    }
}

/// <summary>Contrôleur de test, découvert comme partie d'application par <see cref="ApiSwaggerDocumentationTests"/> (public et de premier niveau, sinon MVC l'ignore).</summary>
[ApiController]
[Route("api/swagger-probe")]
public sealed class SwaggerProbeController : ControllerBase
{
    /// <summary>Renvoie la sonde de documentation Swagger.</summary>
    [HttpGet]
    public IActionResult Get() => Ok();
}
