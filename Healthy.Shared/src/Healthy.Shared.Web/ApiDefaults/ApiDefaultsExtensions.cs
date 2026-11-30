using Asp.Versioning;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Cors;
using Healthy.Shared.Infrastructure.Middleware;
using Healthy.Shared.Infrastructure.RateLimiting;
using Healthy.Shared.Infrastructure.Telemetry;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi;

namespace Healthy.Shared.Web;

/// <summary>
/// Shared API startup defaults: versioning, Swagger, auth, CORS, correlation ID, rate limiting, and pipeline.
/// Use after adding application- and infrastructure-specific services (and health checks).
/// </summary>
public static class ApiDefaultsExtensions
{
    /// <summary>
    /// Adds shared API services: controllers, API versioning, Swagger, Keycloak auth, CORS, correlation ID, rate limiting.
    /// Call AddApiHealthChecks and application/infrastructure services before or after as needed.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="apiName">Display name for the API (e.g. "Billing API"), used as Swagger document title.</param>
    public static WebApplicationBuilder AddSharedApiDefaults(this WebApplicationBuilder builder, string apiName)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
        })
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
        });
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = apiName, Version = "v1" });

            // D12 : reprend les commentaires XML (///) des assemblies Healthy.* présents à côté de l'exécutable ; un fichier absent n'est pas une erreur.
            foreach (var xmlFile in Directory.EnumerateFiles(AppContext.BaseDirectory, "Healthy.*.xml"))
                options.IncludeXmlComments(xmlFile, includeControllerXmlComments: true);
        });

        services.AddKeycloakJwtAuthentication(configuration, builder.Environment);
        services.AddHealthyCors(configuration);
        services.AddCorrelationId();
        services.AddGlobalExceptionHandler();
        services.AddApiRateLimiting(configuration);
        services.AddHealthyOpenTelemetry(configuration, apiName);

        return builder;
    }

    /// <summary>
    /// Configures the shared API pipeline and maps health checks (<c>/health/live</c>, <c>/health/ready</c>, <c>/health</c>) and controllers with rate limiting.
    /// Call after building the <see cref="WebApplication"/>.
    /// </summary>
    public static WebApplication UseSharedApiDefaults(this WebApplication app)
    {
        app.UseCorrelationId();
        app.UseGlobalExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseHealthyCors();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        // /health/live : liveness sans dépendance (aucune sonde exécutée, 200 tant que le processus répond) ;
        // /health et /health/ready (alias) : readiness, toutes les sondes (PostgreSQL, RabbitMQ...).
        app.MapHealthChecks("/health").WithMetadata(new AllowAnonymousAttribute());
        app.MapHealthChecks("/health/ready").WithMetadata(new AllowAnonymousAttribute());
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).WithMetadata(new AllowAnonymousAttribute());
        app.MapControllers().RequireRateLimiting(RateLimitingServiceCollectionExtensions.DefaultPolicyName);

        return app;
    }
}
