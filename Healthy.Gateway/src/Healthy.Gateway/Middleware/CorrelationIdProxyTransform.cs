using Healthy.Shared.Infrastructure.CorrelationId;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace Healthy.Gateway.Middleware;

/// <summary>
/// YARP request transform that forwards the correlation ID from the current request to the proxied backend request.
/// </summary>
public static class CorrelationIdProxyTransform
{
    /// <summary>
    /// Adds a request transform that sets X-Correlation-ID on the proxy request from HttpContext.Items (replacing the value copied by YARP, never adding a second one).
    /// </summary>
    public static void AddCorrelationIdForwarding(this TransformBuilderContext builderContext)
    {
        builderContext.AddRequestTransform(static transformContext =>
        {
            if (transformContext.HttpContext.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) && value is string correlationId)
            {
                // YARP a déjà copié l'en-tête entrant : le retirer avant de l'ajouter évite une seconde valeur côté backend (AN-05).
                transformContext.ProxyRequest.Headers.Remove(CorrelationIdConstants.HeaderName);
                transformContext.ProxyRequest.Headers.TryAddWithoutValidation(CorrelationIdConstants.HeaderName, correlationId);
            }

            return ValueTask.CompletedTask;
        });
    }
}
