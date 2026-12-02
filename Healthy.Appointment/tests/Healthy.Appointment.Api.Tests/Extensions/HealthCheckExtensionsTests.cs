using Healthy.Shared.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Extensions;

/// <summary>
/// Tests unitaires de <c>HealthCheckExtensions</c>.
/// </summary>
public class HealthCheckExtensionsTests
{
    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenDoesNotThrow()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act & Assert
        Should.NotThrow(() => services.AddApiHealthChecks(configuration));
    }

    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenReturnsServiceCollection()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        var result = services.AddApiHealthChecks(configuration);

        // Assert
        result.ShouldBe(services); // Should return the same instance for method chaining
    }

    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenCanChainAdditionalServices()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = CreateMockConfiguration();

        // Act
        var result = services.AddApiHealthChecks(configuration)
            .AddLogging(); // Test method chaining

        // Assert
        result.ShouldNotBeNull();
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenMissingConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        // Act & Assert
        Should.Throw<InvalidOperationException>(() =>
            services.AddApiHealthChecks(configuration));
    }

    [Fact]
    public void GivenNullConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", null }
            })
            .Build();

        // Act & Assert
        Should.Throw<InvalidOperationException>(() =>
            services.AddApiHealthChecks(configuration));
    }

    private static IConfiguration CreateMockConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", "Host=localhost;Port=5432;Database=HealthyAppointment;Username=postgres;Password=postgres" }
            })
            .Build();
    }
}
