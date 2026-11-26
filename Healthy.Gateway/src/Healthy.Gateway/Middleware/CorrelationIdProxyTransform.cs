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
    /// Ajoute une transformation de requête qui positionne X-Correlation-ID sur la requête proxifiée à partir de HttpContext.Items (elle remplace la valeur copiée par YARP, sans jamais en ajouter une seconde).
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
