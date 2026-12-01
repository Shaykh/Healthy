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
/// Middleware global de gestion des exceptions. Intercepte les exceptions non gérées, les consigne
/// avec le <c>CorrelationId</c> et renvoie une réponse HTTP 500 <c>ProblemDetails</c> (RFC 7807) cohérente ; en Development, le message et la pile de l'exception y sont ajoutés.
/// </summary>
/// <remarks>
/// Implémente <see cref="IMiddleware"/> pour que les dépendances à portée limitée (par exemple <see cref="ICorrelationIdAccessor"/>)
/// soient résolues par requête ; un middleware conventionnel serait activé à la construction du pipeline depuis le fournisseur racine.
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

    /// <summary>Appelle le middleware suivant ; toute exception non gérée est journalisée puis convertie en réponse <c>ProblemDetails</c> HTTP 500.</summary>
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
/// Méthodes d'extension pour enregistrer le middleware global de gestion des exceptions.
/// </summary>
public static class GlobalExceptionMiddlewareExtensions
{
    /// <summary>
    /// Enregistre <see cref="GlobalExceptionMiddleware"/> pour une activation par requête (nécessaire pour les dépendances à portée limitée).
    /// À appeler dans la configuration du service, avec le démarrage partagé des API.
    /// </summary>
    public static IServiceCollection AddGlobalExceptionHandler(this IServiceCollection services)
    {
        services.AddTransient<GlobalExceptionMiddleware>();
        return services;
    }

    /// <summary>
    /// Ajoute le middleware global de gestion des exceptions au pipeline.
    /// À enregistrer tôt pour envelopper tous les middlewares et endpoints suivants.
    /// </summary>
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app)
    {
        return app.UseMiddleware<GlobalExceptionMiddleware>();
    }
}
