using Healthy.Payment.Api.Controllers;
using Healthy.Payment.Application;
using Healthy.Payment.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Testing.Api;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Healthy.Payment.Api.Tests.Controllers;

/// <summary>Tout paramètre <c>[FromServices]</c> est résolvable dans le conteneur construit comme dans <c>Program</c> (sans Docker).</summary>
public class FromServicesResolutionTests
{
    [Fact]
    public void GivenApiContainerBuiltLikeProgram_WhenResolvingFromServicesParameters_ThenAllAreResolvable()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test;Username=test;Password=test",
            ["ConnectionStrings:PaymentSystem"] = "Host=localhost;Database=test;Username=system;Password=test",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["RabbitMQ:ExchangeName"] = "unit-test-exchange",
            ["Payment:Provider"] = "Simulator",
            ["Payment:Webhook:Secret"] = "test-secret"
        });
        builder.AddSharedApiDefaults("Payment API");
        builder.Services.AddApplicationServices();
        builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
        builder.Services.AddApiHealthChecks(builder.Configuration);
        using var app = builder.Build();

        var result = FromServicesResolution.Verify(app.Services, [typeof(PaymentsController).Assembly]);

        result.ThrowIfFailed();
        result.ParametersChecked.ShouldBeGreaterThan(0);
    }
}
