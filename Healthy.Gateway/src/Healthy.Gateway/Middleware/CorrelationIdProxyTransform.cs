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
    /// Adds a request transform that sets X-Correlation-ID on the proxy request from HttpContext.Items.
    /// </summary>
    public static void AddCorrelationIdForwarding(this TransformBuilderContext builderContext)
    {
        builderContext.AddRequestTransform(static transformContext =>
        {
            if (transformContext.HttpContext.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) && value is string correlationId)
            {
                transformContext.ProxyRequest.Headers.TryAddWithoutValidation(CorrelationIdConstants.HeaderName, correlationId);
            }

            return ValueTask.CompletedTask;
        });
    }
}
