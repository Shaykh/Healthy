using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.RateLimiting;

/// <summary>
/// Limitation de débit partagée par la gateway et les API de backend, pour que les appels directs aux backends soient eux aussi limités.
/// Lit la section de configuration <c>RateLimiting</c>. La même politique (fenêtre fixe, partition par utilisateur ou par IP) peut être utilisée partout.
/// </summary>
public static class RateLimitingServiceCollectionExtensions
{
    /// <summary>Nom de la politique de limitation de débit par défaut.</summary>
    public const string DefaultPolicyName = "default";

    /// <summary>
    /// Ajoute la limitation de débit avec la politique par défaut (fenêtre fixe par client : identifiant de l'utilisateur authentifié, sinon IP).
    /// Configuration : <c>RateLimiting:Disabled</c> (booléen), <c>RateLimiting:Default:PermitLimit</c> (entier, 100 par défaut), <c>RateLimiting:Default:WindowSeconds</c> (entier, 60 par défaut).
    /// Quand <c>Disabled</c> vaut <see langword="true"/> ou que <c>PermitLimit</c> est inférieur ou égal à 0, une limite très élevée est appliquée : la limitation est alors sans effet.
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
