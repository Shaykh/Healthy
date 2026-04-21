using System.Net;
using System.Text.Json;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Infrastructure.CorrelationId;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Infrastructure.Middleware;

/// <summary>
/// Global exception handling middleware. Catches unhandled exceptions, logs them
/// with CorrelationId and returns a consistent RFC 7807 ProblemDetails response.
/// </summary>
/// <remarks>
/// Implements <see cref="IMiddleware"/> so scoped dependencies (e.g. <see cref="ICorrelationIdAccessor"/>)
/// are resolved per request; conventional middleware would activate at pipeline build from the root provider.
/// </remarks>
public sealed class GlobalExceptionMiddleware(
    ILogger<GlobalExceptionMiddleware> logger,
    IHostEnvironment environment,
    ICorrelationIdAccessor correlationIdAccessor) : IMiddleware
{
    private readonly ILogger<GlobalExceptionMiddleware> _logger = logger;
    private readonly IHostEnvironment _environment = environment;
    private readonly ICorrelationIdAccessor _correlationIdAccessor = correlationIdAccessor;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception {" + LogPropertyNames.CorrelationId + "}: {Message}", _correlationIdAccessor.GetCorrelationId(), ex.Message);
            await WriteProblemDetailsResponseAsync(context, ex);
        }
    }

    private async Task WriteProblemDetailsResponseAsync(HttpContext context, Exception exception)
    {
        var correlationId = _correlationIdAccessor.GetCorrelationId();

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.Headers[CorrelationIdConstants.HeaderName] = correlationId;

        var problemDetails = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.6.1",
            Title = "An unexpected error occurred",
            Status = StatusCodes.Status500InternalServerError,
            Detail = _environment.IsDevelopment()
                ? exception.Message
                : "An unexpected error occurred. Please try again later."
        };

        problemDetails.Extensions["correlationId"] = correlationId;

        if (_environment.IsDevelopment())
        {
            problemDetails.Extensions["exception"] = new
            {
                type = exception.GetType().FullName,
                stackTrace = exception.StackTrace
            };
        }

        await context.Response.WriteAsync(
            JsonSerializer.Serialize(problemDetails, JsonOptions));
    }
}

/// <summary>
/// Extension methods for registering the global exception middleware.
/// </summary>
public static class GlobalExceptionMiddlewareExtensions
{
    /// <summary>
    /// Registers <see cref="GlobalExceptionMiddleware"/> for activation per request (required for scoped dependencies).
    /// Call from service configuration alongside shared API startup.
    /// </summary>
    public static IServiceCollection AddGlobalExceptionHandler(this IServiceCollection services)
    {
        services.AddTransient<GlobalExceptionMiddleware>();
        return services;
    }

    /// <summary>
    /// Adds the global exception handling middleware to the pipeline.
    /// Should be registered early so it wraps all subsequent middleware and endpoints.
    /// </summary>
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app)
    {
        return app.UseMiddleware<GlobalExceptionMiddleware>();
    }
}
