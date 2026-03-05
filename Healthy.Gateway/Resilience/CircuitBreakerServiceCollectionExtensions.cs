using Yarp.ReverseProxy.Forwarder;

namespace Healthy.Gateway.Resilience;

/// <summary>
/// Registers the circuit breaker for Gateway→backend requests and replaces the default forwarder HTTP client factory.
/// </summary>
public static class CircuitBreakerServiceCollectionExtensions
{
    /// <summary>
    /// Adds circuit breaker for proxy requests to backends.
    /// Binds options from configuration section "CircuitBreaker" (optional).
    /// </summary>
    public static IServiceCollection AddGatewayCircuitBreaker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CircuitBreakerOptions>(configuration.GetSection(CircuitBreakerOptions.SectionName));
        services.AddSingleton<IForwarderHttpClientFactory, CircuitBreakerForwarderHttpClientFactory>();
        return services;
    }
}
