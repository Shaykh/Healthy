using Healthy.Shared.HealthChecks;
using Healthy.Shared.Testing.Contracts;
using Healthy.Shared.Web;
using Healthy.Staff.Api.Json;
using Healthy.Staff.Application;
using Healthy.Staff.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;
using Xunit.Sdk;

namespace Healthy.Staff.Api.Tests.Contract;

/// <summary>
/// D9 (CT-09-010) : toute route exposée par l'API Staff figure dans <c>docs/api-reference/openapi.yaml</c> (<c>x-service: Staff</c>) ou dans
/// <c>legacy-endpoints.txt</c> (routes d'avant le contrat, liste qui ne peut que décroître). Le conteneur est construit comme dans <c>Program</c>
/// (mêmes méthodes d'extension, à tenir alignées) mais l'hôte n'est jamais démarré : aucun Docker.
/// </summary>
public class ContractCoverageTests
{
    private const string Service = "Staff";

    private static WebApplication BuildApp(Action<WebApplication>? addRoutes = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test;Username=test;Password=test",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["RabbitMQ:ExchangeName"] = "unit-test-exchange"
        });
        builder.AddSharedApiDefaults("Staff API");
        // Le point d'entrée des tests est l'hôte de test : les contrôleurs de l'API sont déclarés explicitement comme parties d'application.
        builder.Services.AddControllers().AddApplicationPart(typeof(Program).Assembly);
        builder.Services.AddApplicationServices();
        builder.Services.AddStaffJsonOptions();
        builder.Services.AddInfrastructureServices(builder.Configuration);
        builder.Services.AddApiHealthChecks(builder.Configuration);
        var app = builder.Build();
        app.UseSharedApiDefaults();
        addRoutes?.Invoke(app);
        return app;
    }

    private static ContractCoverageResult Verify(WebApplication app)
    {
        var contract = OpenApiContractCoverage.ContractRoutes(OpenApiContractCoverage.FindOpenApiPath(), Service);
        var legacy = OpenApiContractCoverage.ReadLegacyEndpoints(Path.Combine(AppContext.BaseDirectory, "Contract", "legacy-endpoints.txt"));
        return OpenApiContractCoverage.Verify(OpenApiContractCoverage.ExposedRoutes(app), contract, legacy);
    }

    [Fact]
    public void Given_ExposedRoutes_When_ComparedToContractAndLegacyList_Then_EveryRouteIsCoveredAndTheListStaysCurrent()
    {
        using var app = BuildApp();

        Verify(app).ThrowIfFailed();
    }

    [Fact]
    public void Given_RouteOutsideContractAndLegacyList_When_Verified_Then_CoverageFails()
    {
        using var app = BuildApp(a => a.MapGet("/api/v1/__contract-probe", () => "probe"));

        var result = Verify(app);

        result.Failures.ShouldContain(failure => failure.Contains("GET /api/__contract-probe"));
        Should.Throw<XunitException>(result.ThrowIfFailed);
    }
}
