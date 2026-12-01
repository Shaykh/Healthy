using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Yarp.ReverseProxy.Forwarder;

namespace Healthy.Gateway.Resilience;

/// <summary>
/// Fabrique de clients HTTP du forwarder YARP qui enveloppe la chaîne de handlers par défaut avec un circuit breaker.
/// Un circuit breaker (et un <c>HttpMessageInvoker</c>) par cluster, réutilisé pendant toute la durée de vie de la fabrique.
/// </summary>
public sealed class CircuitBreakerForwarderHttpClientFactory(
    IOptions<CircuitBreakerOptions> options,
    ILogger<CircuitBreakerForwarderHandler> handlerLogger,
    ILogger<CircuitBreakerForwarderHttpClientFactory> logger) : IForwarderHttpClientFactory
{
    private readonly IOptions<CircuitBreakerOptions> _options = options;
    private readonly ILogger<CircuitBreakerForwarderHandler> _handlerLogger = handlerLogger;
    private readonly ILogger<CircuitBreakerForwarderHttpClientFactory> _logger = logger;
    private readonly ConcurrentDictionary<string, HttpMessageInvoker> _cache = new();

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context)
    {
        var clusterId = context.ClusterId ?? "default";
        return _cache.GetOrAdd(clusterId, _ => CreateInvoker(clusterId));
    }

    private HttpMessageInvoker CreateInvoker(string clusterId)
    {
        var connectTimeout = TimeSpan.FromSeconds(Math.Max(1, _options.Value.ConnectTimeoutSeconds));
        var socketsHandler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = connectTimeout,
            AllowAutoRedirect = false,
            UseProxy = false
        };

        var circuitBreakerHandler = new CircuitBreakerForwarderHandler(_options, _handlerLogger)
        {
            InnerHandler = socketsHandler
        };

        _logger.LogDebug("Created circuit-breaker-protected forwarder client for cluster {ClusterId}", clusterId);
        return new HttpMessageInvoker(circuitBreakerHandler, disposeHandler: false);
    }
}
