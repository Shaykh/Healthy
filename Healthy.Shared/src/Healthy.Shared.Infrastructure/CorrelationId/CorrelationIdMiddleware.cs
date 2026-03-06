using Healthy.Shared.Application.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Middleware that ensures every request has a correlation ID: reads from X-Correlation-ID header
/// or generates one, stores it in HttpContext.Items, adds it to the response, and adds it to the log scope.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<CorrelationIdMiddleware> _logger = logger;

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
