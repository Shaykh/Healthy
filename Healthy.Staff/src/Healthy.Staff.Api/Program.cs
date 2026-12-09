using Healthy.Shared.HealthChecks;
using Healthy.Shared.Web;
using Healthy.Staff.Api.Json;
using Healthy.Staff.Application;
using Healthy.Staff.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.AddSharedApiDefaults("Staff API");
builder.Services.AddApplicationServices();
builder.Services.AddStaffJsonOptions();
builder.Services.AddInfrastructureServices(builder.Configuration, builder.Environment);
builder.Services.AddApiHealthChecks(builder.Configuration);

var app = builder.Build();
app.UseSharedApiDefaults();

await app.RunAsync();

/// <summary>Point d'entrée exposé aux tests d'intégration (<c>WebApplicationFactory&lt;Program&gt;</c>).</summary>
public partial class Program;
