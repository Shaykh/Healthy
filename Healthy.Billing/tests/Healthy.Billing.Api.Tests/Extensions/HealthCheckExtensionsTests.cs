using Healthy.Billing.Api.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Api.Tests.Extensions;

public class HealthCheckExtensionsTests
{
    [Fact]
    public void GivenValidConfiguration_WhenAddingApiHealthChecks_ThenAddsHealthChecks()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ConnectionStrings:DefaultConnection", "Host=localhost;Database=test;Username=test;Password=test" }
            })
            .Build();

        var result = services.AddApiHealthChecks(configuration);

        result.ShouldBe(services);
    }

    [Fact]
    public void GivenMissingConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        Should.Throw<InvalidOperationException>(() => services.AddApiHealthChecks(configuration));
    }

    [Fact]
    public void GivenNullConnectionString_WhenAddingApiHealthChecks_ThenThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { { "ConnectionStrings:DefaultConnection", null! } })
            .Build();

        Should.Throw<InvalidOperationException>(() => services.AddApiHealthChecks(configuration));
    }
}
