using Healthy.MedicalRecords.Application;
using Healthy.MedicalRecords.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Medical Records API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();

await app.RunAsync();
