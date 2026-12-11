using Healthy.Directory.Api.Controllers;
using Healthy.Directory.Application;
using Healthy.Directory.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Testing.Api;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Healthy.Directory.Api.Tests.Controllers;

/// <summary>
/// D15 : tout paramètre <c>[FromServices]</c> de toute action des contrôleurs de l'API Directory est résolvable dans le conteneur réel. Le conteneur est construit comme
/// dans <c>Program</c> mais l'hôte n'est jamais démarré (aucun Docker). Construit en Development, il active <c>ValidateOnBuild</c> : une injection par constructeur
/// non résolvable (handlers d'intégration, décorateurs, deux contextes EF) fait échouer <c>Build()</c>. À garder aligné sur <c>Program.cs</c>.
/// </summary>
public class FromServicesResolutionTests
{
    [Fact]
    public void GivenApiContainerBuiltLikeProgram_WhenResolvingFromServicesParameters_ThenAllAreResolvable()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test;Username=test;Password=test",
            ["ConnectionStrings:DirectorySystem"] = "Host=localhost;Database=test;Username=system;Password=test",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["RabbitMQ:ExchangeName"] = "unit-test-exchange"
        });
        builder.AddSharedApiDefaults("Directory API");
        builder.Services.AddApplicationServices();
        builder.Services.AddInfrastructureServices(builder.Configuration);
        builder.Services.AddApiHealthChecks(builder.Configuration);
        using var app = builder.Build();

        var result = FromServicesResolution.Verify(app.Services, [typeof(EstablishmentsController).Assembly]);

        result.ThrowIfFailed();
        result.ParametersChecked.ShouldBeGreaterThan(0);
    }
}
