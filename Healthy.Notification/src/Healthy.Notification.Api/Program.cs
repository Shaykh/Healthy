using Asp.Versioning;
using Healthy.Notification.Application;
using Healthy.Notification.Api.Extensions;
using Healthy.Notification.Infrastructure;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Cors;
using Healthy.Shared.Infrastructure.Middleware;
using Healthy.Shared.Infrastructure.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
});
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Notification API", Version = "v1" });
});

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);
builder.Services.AddKeycloakJwtAuthentication(builder.Configuration);

builder.Services.AddHealthyCors(builder.Configuration);
builder.Services.AddCorrelationId();
builder.Services.AddApiRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseCorrelationId();
app.UseGlobalExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseHealthyCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health").WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());
app.MapControllers().RequireRateLimiting(RateLimitingServiceCollectionExtensions.DefaultPolicyName);

await app.RunAsync();
