using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application;
using Healthy.Appointment.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Testing.Api;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>
/// D15 : tout paramètre <c>[FromServices]</c> de toute action des contrôleurs de l'API Appointment est résolvable dans le conteneur réel.
/// Le conteneur est construit comme dans <c>Program</c> (mêmes méthodes d'extension) mais l'hôte n'est jamais démarré : aucun Docker, aucune connexion
/// à PostgreSQL ni à RabbitMQ. Les contrôleurs, actions et paramètres sont énumérés par réflexion.
/// Construit en environnement Development, le conteneur active <c>ValidateOnBuild</c> : <c>builder.Build()</c> échoue aussi si une
/// injection par constructeur n'est pas résolvable (handlers CQRS et leurs décorateurs, handlers d'événements de domaine).
/// <c>Program</c> n'est pas utilisé directement parce que la fabrique des tests d'API (<c>ApiFactoryBase</c>) exige Docker
/// (Testcontainers) : ce test doit donc rester aligné sur les appels de <c>Program.cs</c> (à mettre à jour en même temps).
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
            ["ConnectionStrings:AppointmentSystem"] = "Host=localhost;Database=test;Username=system;Password=test",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["RabbitMQ:ExchangeName"] = "unit-test-exchange"
        });
        builder.AddSharedApiDefaults("Appointment API");
        builder.Services.AddApplicationServices();
        builder.Services.AddInfrastructureServices(builder.Configuration);
        builder.Services.AddApiHealthChecks(builder.Configuration);
        using var app = builder.Build();

        var result = FromServicesResolution.Verify(app.Services, [typeof(AppointmentsController).Assembly]);

        result.ThrowIfFailed();
        result.ParametersChecked.ShouldBeGreaterThan(0);
    }
}
