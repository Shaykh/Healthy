using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.RateLimiting;

/// <summary>
/// Shared rate limiting for gateway and backend APIs. Use so that direct calls to backends are also limited.
/// Reads from configuration section "RateLimiting". Same policy (fixed window, partition by user or IP) can be used everywhere.
/// </summary>
public static class RateLimitingServiceCollectionExtensions
{
    public const string DefaultPolicyName = "default";

    /// <summary>
    /// Adds rate limiting with the default policy (fixed window per client: authenticated user id or IP).
    /// Config: RateLimiting:Disabled (bool), RateLimiting:Default:PermitLimit (int), RateLimiting:Default:WindowSeconds (int).
    /// When Disabled is true or PermitLimit is 0, uses a high limit so rate limiting is effectively off.
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var disabled = section.GetValue("Disabled", false);
        var permitLimit = section.GetValue("Default:PermitLimit", 100);
        var windowSeconds = section.GetValue("Default:WindowSeconds", 60);

        if (disabled || permitLimit <= 0)
            permitLimit = 100_000;

        var windowSecondsCaptured = windowSeconds;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(DefaultPolicyName, context =>
            {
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
                    Window = TimeSpan.FromSeconds(windowSecondsCaptured),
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
                    : windowSecondsCaptured;

                context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    error = "Too many requests",
                    message = "Rate limit exceeded. Please retry later.",
                    retryAfterSeconds
                }, cancellationToken);
            };
        });

        return services;
    }
}
