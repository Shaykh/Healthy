using Healthy.Directory.Application;
using Healthy.Directory.Infrastructure;
using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Directory API");
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();

await app.RunAsync();

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
