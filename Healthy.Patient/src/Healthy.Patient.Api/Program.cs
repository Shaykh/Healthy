using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application;
using Healthy.Patient.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Patient API");
builder.Services.AddApplicationServices();
builder.Services.AddScoped<CancelPendingDeletionFilter>();
builder.Services.AddScoped<LegacyStaffSystemAccessFilter>();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();

await app.RunAsync();

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
