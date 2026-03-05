using Healthy.Gateway.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;
using Xunit;
using Yarp.ReverseProxy.Forwarder;

namespace Healthy.Gateway.Tests.Resilience;

public class CircuitBreakerForwarderHttpClientFactoryTests
{
    [Fact]
    public void CreateClient_WhenSameClusterId_ReturnsSameInvoker()
    {
        var options = Options.Create(new CircuitBreakerOptions());
        var handlerLogger = new Mock<ILogger<CircuitBreakerForwarderHandler>>().Object;
        var factoryLogger = new Mock<ILogger<CircuitBreakerForwarderHttpClientFactory>>().Object;
        var factory = new CircuitBreakerForwarderHttpClientFactory(options, handlerLogger, factoryLogger);

        var context = new ForwarderHttpClientContext { ClusterId = "billing" };
        var invoker1 = factory.CreateClient(context);
        var invoker2 = factory.CreateClient(context);

        invoker1.ShouldBeSameAs(invoker2);
    }

    [Fact]
    public void CreateClient_WhenDifferentClusterIds_ReturnsDifferentInvokers()
    {
        var options = Options.Create(new CircuitBreakerOptions());
        var handlerLogger = new Mock<ILogger<CircuitBreakerForwarderHandler>>().Object;
        var factoryLogger = new Mock<ILogger<CircuitBreakerForwarderHttpClientFactory>>().Object;
        var factory = new CircuitBreakerForwarderHttpClientFactory(options, handlerLogger, factoryLogger);

        var invoker1 = factory.CreateClient(new ForwarderHttpClientContext { ClusterId = "billing" });
        var invoker2 = factory.CreateClient(new ForwarderHttpClientContext { ClusterId = "patient" });

        invoker1.ShouldNotBeSameAs(invoker2);
    }

    [Fact]
    public void CreateClient_WhenClusterIdNull_UsesDefaultKey()
    {
        var options = Options.Create(new CircuitBreakerOptions());
        var handlerLogger = new Mock<ILogger<CircuitBreakerForwarderHandler>>().Object;
        var factoryLogger = new Mock<ILogger<CircuitBreakerForwarderHttpClientFactory>>().Object;
        var factory = new CircuitBreakerForwarderHttpClientFactory(options, handlerLogger, factoryLogger);

        var context = new ForwarderHttpClientContext { ClusterId = null! };
        var invoker = factory.CreateClient(context);

        invoker.ShouldNotBeNull();
    }
}
