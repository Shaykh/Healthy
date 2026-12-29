using Healthy.Gateway.Extensions;
using Healthy.Gateway.Middleware;
using Healthy.Gateway.Resilience;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Caching;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Cors;
using Healthy.Shared.Infrastructure.Middleware;
using Healthy.Shared.Infrastructure.RateLimiting;
using Healthy.Shared.Infrastructure.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthyOpenTelemetry(builder.Configuration, "Healthy.Gateway");
builder.Configuration.AddSimulatorCheckoutRoute();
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
// D14 : erreurs sans corps (401, 403, 404, 405) et erreurs du proxy YARP (502, 504) au format problem+json C11.
app.UseProblemDetailsStatusCodePages(gateway: true);
app.UseHttpsRedirection();
app.UseHealthyCors();
app.UseAuthentication();
app.UseEstablishmentHeader();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
    app.UseGatewaySwaggerUI();

app.MapReverseProxy()
    .RequireRateLimiting(RateLimitingServiceCollectionExtensions.DefaultPolicyName);
app.MapGatewaySwaggerEndpoints();

// /health/live : liveness sans dépendance (200 si le processus répond) ; /health et /health/ready : santé agrégée des backends (200 uniquement si tous sains)
app.MapGatewayHealthEndpoints();

await app.RunAsync();

/// <summary>
/// Point d'entrée exposé aux tests (<c>WebApplicationFactory</c>) ; la classe est générée par les instructions de niveau supérieur.
/// </summary>
public partial class Program;

