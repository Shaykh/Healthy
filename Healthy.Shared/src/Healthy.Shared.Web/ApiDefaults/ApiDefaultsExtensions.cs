using Asp.Versioning;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Cors;
using Healthy.Shared.Infrastructure.Middleware;
using Healthy.Shared.Infrastructure.RateLimiting;
using Healthy.Shared.Infrastructure.Telemetry;
using Healthy.Shared.Web.Establishments;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.OpenApi;

namespace Healthy.Shared.Web;

/// <summary>
/// Valeurs par défaut du démarrage des API : versionnement, Swagger, authentification, CORS, identifiant de corrélation, limitation de débit et pipeline.
/// À utiliser après l'ajout des services propres à l'application et à l'infrastructure (et des health checks).
/// </summary>
public static class ApiDefaultsExtensions
{
    /// <summary>
    /// Ajoute les services communs des API : contrôleurs, versionnement, Swagger, authentification Keycloak, CORS, identifiant de corrélation, limitation de débit.
    /// Appeler <c>AddApiHealthChecks</c> et enregistrer les services applicatifs et d'infrastructure avant ou après, selon le besoin.
    /// </summary>
    /// <param name="builder">Builder de l'application web.</param>
    /// <param name="apiName">Nom d'affichage de l'API (par exemple « Billing API »), utilisé comme titre du document Swagger.</param>
    public static WebApplicationBuilder AddSharedApiDefaults(this WebApplicationBuilder builder, string apiName)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddControllers(options => options.Filters.Add<ProblemDetailsEnrichmentFilter>());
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
        services.AddEstablishmentContext();
        services.AddIdempotency(configuration);
        services.AddGlobalExceptionHandler();
        services.AddApiRateLimiting(configuration);
        services.AddHealthyOpenTelemetry(configuration, apiName);

        return builder;
    }

    /// <summary>
    /// Configure le pipeline commun des API, mappe les health checks (<c>/health/live</c>, <c>/health/ready</c>, <c>/health</c>) et les contrôleurs avec limitation de débit.
    /// À appeler après la construction du <see cref="WebApplication"/>.
    /// </summary>
    public static WebApplication UseSharedApiDefaults(this WebApplication app)
    {
        app.UseCorrelationId();
        app.UseGlobalExceptionHandler();
        app.UseProblemDetailsStatusCodePages();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseHealthyCors();
        app.UseAuthentication();
        app.UseEstablishmentContext();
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
