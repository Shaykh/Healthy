using Healthy.MedicalRecords.Application;
using Healthy.MedicalRecords.Api.Extensions;
using Healthy.MedicalRecords.Infrastructure;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddApiHealthChecks(builder.Configuration);
builder.Services.AddKeycloakJwtAuthentication(builder.Configuration);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseGlobalExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());
app.MapControllers();

await app.RunAsync();
