using Healthy.Gateway.Extensions;
using Healthy.Gateway.Middleware;
using Healthy.Gateway.Resilience;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.Cors;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.RateLimiting;
using Healthy.Shared.Infrastructure.Telemetry;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthyOpenTelemetry(builder.Configuration, "Healthy.Gateway");
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(builderContext => builderContext.AddCorrelationIdForwarding());

builder.Services.AddGatewayCircuitBreaker(builder.Configuration);
builder.Services.AddKeycloakJwtAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddRedisDistributedCache(builder.Configuration);
builder.Services.AddBackendHealthChecks(builder.Configuration);
builder.Services.AddGatewaySwagger(builder.Configuration, builder.Environment);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddHealthyCors(builder.Configuration);

var app = builder.Build();

app.UseCorrelationId();
app.UseHttpsRedirection();
app.UseHealthyCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
    app.UseGatewaySwaggerUI();

app.MapReverseProxy()
    .RequireRateLimiting(RateLimitingServiceCollectionExtensions.DefaultPolicyName);
app.MapGatewaySwaggerEndpoints();

// Aggregated health: probes all backend /health endpoints; returns 200 only if all healthy
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var status = report.Status == HealthStatus.Healthy ? 200 : 503;
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            entries = report.Entries.ToDictionary(e => e.Key, e => new
            {
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds
            })
        });
    }
}).AllowAnonymous();

await app.RunAsync();

/// <summary>
/// Point d'entrée exposé aux tests (<c>WebApplicationFactory</c>) ; la classe est générée par les instructions de niveau supérieur.
/// </summary>
public partial class Program;

