using Healthy.Shared.Application.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Middleware qui garantit que chaque requête porte un identifiant de corrélation : il le lit dans l'en-tête <c>X-Correlation-ID</c>
/// ou en génère un, le stocke dans <c>HttpContext.Items</c>, l'ajoute à la réponse et à la portée de log.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<CorrelationIdMiddleware> _logger = logger;

    /// <summary>
    /// Lit ou génère l'identifiant de corrélation, le place dans <c>HttpContext.Items</c> et dans la réponse, ouvre une portée de log, puis appelle le middleware suivant.
    /// </summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[CorrelationIdConstants.HeaderName].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");

        context.Items[CorrelationIdConstants.ItemsKey] = correlationId;

        context.Response.OnStarting(() =>
        {
            if (!context.Response.HasStarted)
                context.Response.Headers[CorrelationIdConstants.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { [LogPropertyNames.CorrelationId] = correlationId }))
        {
            await _next(context);
        }
    }
}
