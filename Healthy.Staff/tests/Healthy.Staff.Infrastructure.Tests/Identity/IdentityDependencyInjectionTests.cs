using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Shouldly;

namespace Healthy.Staff.Infrastructure.Tests.Identity;

/// <summary>Sélection de l'adaptateur d'administration Keycloak par configuration (<c>Keycloak:Admin:Provider</c>).</summary>
public sealed class IdentityDependencyInjectionTests
{
    private static IConfiguration Configuration(string? provider)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=x;Username=x;Password=x",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["Keycloak:Admin:Provider"] = provider,
            ["Keycloak:Admin:BaseUrl"] = "http://keycloak:8080",
            ["Keycloak:Admin:ClientSecret"] = "dev"
        };
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.EnvironmentName).Returns(name);
        return environment.Object;
    }

    [Fact]
    public void Given_SimulatorProvider_When_Registered_Then_TheSimulatorIsTheAdmin()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(Configuration("Simulator"), Environment("Development"));

        services.BuildServiceProvider().GetRequiredService<IProfessionalIdentityAdmin>().ShouldBeOfType<SimulatorProfessionalIdentityAdmin>();
    }

    [Fact]
    public void Given_NoProvider_When_Registered_Then_TheHttpAdapterIsTheDefault()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(Configuration(null), Environment("Production"));

        services.BuildServiceProvider().GetRequiredService<IProfessionalIdentityAdmin>().ShouldBeOfType<KeycloakProfessionalIdentityAdmin>();
    }

    [Fact]
    public void Given_SimulatorInProduction_When_Registered_Then_Refused() =>
        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructureServices(Configuration("Simulator"), Environment("Production")))
            .Message.ShouldContain("Simulator");

    [Fact]
    public void Given_UnknownProvider_When_Registered_Then_Refused() =>
        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructureServices(Configuration("Foo"), Environment("Development")))
            .Message.ShouldContain("Foo");
}
