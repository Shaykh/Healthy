using Healthy.Gateway.Resilience;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;
using Yarp.ReverseProxy.Forwarder;

namespace Healthy.Gateway.Tests.Resilience;

public class CircuitBreakerServiceCollectionExtensionsTests
{
    [Fact]
    public void AddGatewayCircuitBreaker_RegistersCircuitBreakerOptionsAndFactory()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        var result = services.AddGatewayCircuitBreaker(configuration);

        result.ShouldBe(services);
        var provider = services.BuildServiceProvider();
        provider.GetService<IForwarderHttpClientFactory>().ShouldBeOfType<CircuitBreakerForwarderHttpClientFactory>();
        provider.GetService<IOptions<CircuitBreakerOptions>>().ShouldNotBeNull();
    }

    [Fact]
    public void AddGatewayCircuitBreaker_WhenCircuitBreakerSectionPresent_BindsOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "CircuitBreaker:FailureRatio", "0.3" },
                { "CircuitBreaker:BreakDurationSeconds", "60" }
            })
            .Build();

        services.AddGatewayCircuitBreaker(configuration);
        var options = services.BuildServiceProvider().GetRequiredService<IOptions<CircuitBreakerOptions>>().Value;

        options.FailureRatio.ShouldBe(0.3);
        options.BreakDurationSeconds.ShouldBe(60);
    }
}
