using Healthy.Appointment.Application;
using Healthy.Appointment.Api.Extensions;
using Healthy.Appointment.Infrastructure;
using Healthy.Shared.Infrastructure.Authentication;
using Healthy.Shared.Infrastructure.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add Application layer services (MediatR, FluentValidation, etc.)
builder.Services.AddApplicationServices();

// Add Infrastructure layer services (DbContext, Repositories, etc.)
builder.Services.AddInfrastructureServices(builder.Configuration);

// Add health checks
builder.Services.AddApiHealthChecks(builder.Configuration);
builder.Services.AddKeycloakJwtAuthentication(builder.Configuration);

// Add CORS if needed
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

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Map health check endpoint
app.MapHealthChecks("/health").WithMetadata(new Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute());

app.MapControllers();

await app.RunAsync();
