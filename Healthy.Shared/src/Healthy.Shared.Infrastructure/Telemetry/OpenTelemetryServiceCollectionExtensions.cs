using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Healthy.Shared.Infrastructure.Telemetry;

/// <summary>
/// Configure le traçage distribué et les métriques avec OpenTelemetry pour HTTP (ASP.NET Core et HttpClient), avec un export OTLP ou console facultatif.
/// À appeler au démarrage d'une API ou de la Gateway. Pour la propagation des traces RabbitMQ, utiliser les types de messagerie de <c>Healthy.Shared.Infrastructure.Messaging</c>
/// (le producteur et le consommateur injectent et extraient le contexte de trace W3C dans les en-têtes des messages).
/// </summary>
public static class OpenTelemetryServiceCollectionExtensions
{
    private const string ConfigSection = "OpenTelemetry";
    private const string DefaultServiceName = "Healthy.Service";

    /// <summary>
    /// Ajoute le traçage et les métriques OpenTelemetry avec l'instrumentation d'ASP.NET Core et de HttpClient.
    /// Le nom du service est lu dans <c>OpenTelemetry:ServiceName</c>, sinon c'est <paramref name="serviceName"/> qui est utilisé.
    /// L'attribut de ressource <c>deployment.environment</c> vient de <c>OpenTelemetry:DeploymentEnvironment</c>, ou à défaut de <c>ASPNETCORE_ENVIRONMENT</c> / <c>DOTNET_ENVIRONMENT</c>, pour filtrer dans l'outil d'observabilité.
    /// Quand <c>OpenTelemetry:OtlpEndpoint</c> est renseignée, l'export se fait en OTLP ; sinon (ou en plus quand <c>OpenTelemetry:EnableConsoleExporter</c> vaut <see langword="true"/>), il se fait dans la console.
    /// Métriques : durée et nombre des requêtes HTTP serveur (et HttpClient le cas échéant) ; même export que les traces (OTLP et/ou console).
    /// </summary>
    /// <param name="services">Collection de services.</param>
    /// <param name="configuration">Configuration de l'application.</param>
    /// <param name="serviceName">Nom de service par défaut, utilisé quand la configuration n'en fournit pas.</param>
    public static IServiceCollection AddHealthyOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName = DefaultServiceName)
    {
        var section = configuration.GetSection(ConfigSection);
        var name = section["ServiceName"]?.Trim() ?? serviceName;
        var otlpEndpoint = section["OtlpEndpoint"]?.Trim();
        // When OTLP is set, default console off to avoid duplicate output and production console spam
        var enableConsole = section.GetValue<bool?>("EnableConsoleExporter") ?? string.IsNullOrEmpty(otlpEndpoint);
        var deploymentEnvironment = section["DeploymentEnvironment"]?.Trim()
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? string.Empty;

        var resourceBuilder = ResourceBuilder.CreateDefault()
            .AddService(serviceName: name);
        if (!string.IsNullOrEmpty(deploymentEnvironment))
            resourceBuilder = resourceBuilder.AddAttributes(new Dictionary<string, object> { ["deployment.environment"] = deploymentEnvironment });

        services.AddOpenTelemetry()
            .ConfigureResource(resource =>
            {
                resource.AddService(serviceName: name);
                if (!string.IsNullOrEmpty(deploymentEnvironment))
                    resource.AddAttributes(new Dictionary<string, object> { ["deployment.environment"] = deploymentEnvironment });
            })
            .WithTracing(builder =>
            {
                builder
                    .SetResourceBuilder(resourceBuilder)
                    .AddSource(TraceContextPropagation.MessagingActivitySourceName)
                    .AddAspNetCoreInstrumentation(opt =>
                    {
                        opt.RecordException = true;
                        opt.EnrichWithHttpRequest = static (activity, request) =>
                        {
                            activity.SetTag("http.user_agent", request.Headers.UserAgent.ToString());
                        };
                    })
                    .AddHttpClientInstrumentation(opt =>
                    {
                        opt.RecordException = true;
                    });

                if (!string.IsNullOrEmpty(otlpEndpoint))
                {
                    builder.AddOtlpExporter(opt =>
                    {
                        opt.Protocol = OtlpExportProtocol.HttpProtobuf;
                        opt.Endpoint = new Uri(otlpEndpoint);
                    });
                }

                if (enableConsole)
                {
                    builder.AddConsoleExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .SetResourceBuilder(resourceBuilder)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (!string.IsNullOrEmpty(otlpEndpoint))
                {
                    metrics.AddOtlpExporter(opt =>
                    {
                        opt.Protocol = OtlpExportProtocol.HttpProtobuf;
                        opt.Endpoint = new Uri(otlpEndpoint);
                    });
                }

                if (enableConsole)
                {
                    metrics.AddConsoleExporter((_, readerOptions) =>
                    {
                        readerOptions.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 10000;
                    });
                }
            });

        return services;
    }
}
