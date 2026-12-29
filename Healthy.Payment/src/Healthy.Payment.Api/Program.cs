using Healthy.Payment.Api;
using Healthy.Payment.Application;
using Healthy.Payment.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Payment API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddPaymentIdempotencyFingerprintKey();
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();
app.MapSimulatorCheckoutPage();

await app.RunAsync();

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
