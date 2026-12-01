using Healthy.Shared.Infrastructure.CorrelationId;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace Healthy.Gateway.Middleware;

/// <summary>
/// Transformation YARP des requêtes qui transmet l'identifiant de corrélation de la requête courante à la requête envoyée au service en aval.
/// </summary>
public static class CorrelationIdProxyTransform
{
    /// <summary>
    /// Ajoute une transformation de requête qui positionne X-Correlation-ID sur la requête proxifiée à partir de <c>HttpContext.Items</c> (elle remplace la valeur copiée par YARP, sans jamais en ajouter une seconde).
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
