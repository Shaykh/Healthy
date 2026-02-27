using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Healthy.Gateway.Extensions;

/// <summary>
/// Configures rate limiting at the gateway (fixed window per IP or per authenticated user).
/// Limits apply only to proxied API routes; /health and /swagger are excluded.
/// </summary>
public static class RateLimitExtensions
{
    public const string DefaultPolicyName = "default";

    /// <summary>
    /// Adds rate limiting services and the default policy.
    /// Reads from configuration section "RateLimiting" (optional). When disabled or missing, uses high limits so behavior is effectively off.
    /// </summary>
    public static IServiceCollection AddGatewayRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var disabled = section.GetValue("Disabled", false);
        var permitLimit = section.GetValue("Default:PermitLimit", 100);
        var windowSeconds = section.GetValue("Default:WindowSeconds", 60);

        if (disabled || permitLimit <= 0)
            permitLimit = 100_000;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(DefaultPolicyName, context =>
            {
                // Partition by authenticated user (sub) when present, otherwise by client IP
                var key = context.User?.Identity?.IsAuthenticated == true
                    ? context.User.FindFirst("sub")?.Value
                      ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                      ?? context.Connection.RemoteIpAddress?.ToString()
                      ?? "anonymous"
                    : context.Connection.RemoteIpAddress?.ToString()
                      ?? "anonymous";

                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                });
            });

            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/json";

                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfterValue)
                    ? (int)retryAfterValue.TotalSeconds
                    : windowSeconds;

                context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    error = "Too many requests",
                    message = "Rate limit exceeded. Please retry later.",
                    retryAfterSeconds = retryAfterSeconds
                }, cancellationToken);
            };
        });

        return services;
    }
}
