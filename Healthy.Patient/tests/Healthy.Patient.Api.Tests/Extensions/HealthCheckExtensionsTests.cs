using Healthy.Shared.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.Api.Tests.Extensions;

/// <summary>
/// Tests unitaires de <c>HealthCheckExtensions</c>.
/// </summary>
public class HealthCheckExtensionsTests
{
    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenDoesNotThrow()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        Should.NotThrow(() => services.AddApiHealthChecks(configuration));
    }

    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenReturnsServiceCollection()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        var result = services.AddApiHealthChecks(configuration);

        result.ShouldBe(services);
    }

    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenCanChainAdditionalServices()
    {
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        var result = services.AddApiHealthChecks(configuration)
            .AddLogging();

        result.ShouldNotBeNull();
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenMissingConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        Should.Throw<InvalidOperationException>(() =>
            services.AddApiHealthChecks(configuration));
    }

    [Fact]
    public void GivenNullConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", null }
            })
            .Build();

        Should.Throw<InvalidOperationException>(() =>
            services.AddApiHealthChecks(configuration));
    }

    private static IConfiguration CreateMockConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", "Host=localhost;Port=5432;Database=HealthyPatient;Username=postgres;Password=postgres" }
            })
            .Build();
    }
}
