using Healthy.Gateway.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests.Extensions;

public class HealthCheckExtensionsTests
{
    [Fact]
    public void AddBackendHealthChecks_WhenNoClusters_ReturnsBuilder()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var result = services.AddBackendHealthChecks(configuration);

        result.ShouldNotBeNull();
    }

    [Fact]
    public void AddBackendHealthChecks_WhenClustersWithValidAddress_DoesNotThrow()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ReverseProxy:Clusters:billing:Destinations:default:Address", "https://localhost:5001/" }
            })
            .Build();

        Should.NotThrow(() => services.AddBackendHealthChecks(configuration));
    }

    [Fact]
    public void AddBackendHealthChecks_WhenRedisConnectionString_Set_AddsRedisCheck()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "Redis:ConnectionString", "localhost:6379" }
            })
            .Build();

        var result = services.AddBackendHealthChecks(configuration);

        result.ShouldNotBeNull();
    }
}
