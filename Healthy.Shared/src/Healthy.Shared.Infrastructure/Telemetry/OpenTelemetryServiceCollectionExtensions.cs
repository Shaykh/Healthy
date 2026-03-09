using Healthy.Shared.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Healthy.Shared.Infrastructure.Telemetry;

/// <summary>
/// Configures distributed tracing and metrics with OpenTelemetry for HTTP (ASP.NET Core and HttpClient) and optional OTLP/Console export.
/// Call from API or Gateway startup. For RabbitMQ trace propagation, use the messaging types in Healthy.Shared.Infrastructure.Messaging
/// (publisher and consumer inject/extract W3C trace context via message headers).
/// </summary>
public static class OpenTelemetryServiceCollectionExtensions
{
    private const string ConfigSection = "OpenTelemetry";
    private const string DefaultServiceName = "Healthy.Service";

    /// <summary>
    /// Adds OpenTelemetry tracing and metrics with ASP.NET Core and HttpClient instrumentation.
    /// Service name is read from configuration "OpenTelemetry:ServiceName" or uses the provided <paramref name="serviceName"/>.
    /// Resource attribute "deployment.environment" is set from "OpenTelemetry:DeploymentEnvironment", or from ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT when not specified, for filtering in the observability backend.
    /// When "OpenTelemetry:OtlpEndpoint" is set, exports to OTLP; otherwise (or in addition when "OpenTelemetry:EnableConsoleExporter" is true) exports to console.
    /// Metrics: HTTP server request duration and count (and HttpClient when applicable); export same as traces (OTLP and/or console).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="serviceName">Default service name when not specified in configuration.</param>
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
