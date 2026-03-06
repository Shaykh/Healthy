using Healthy.Billing.Application;
using Healthy.Billing.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Billing API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();

await app.RunAsync();
