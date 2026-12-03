using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Infrastructure.Middleware;

/// <summary>
/// Réponses d'erreur <b>sans corps</b> au format problem+json de la plateforme (décision D14, C11) : 401 <c>auth.unauthenticated</c>,
/// 403 <c>auth.forbidden</c>, 404 de routage <c>common.route_not_found</c>, 405 <c>common.method_not_allowed</c> ; à la Gateway, en plus,
/// 502 <c>gateway.upstream_unavailable</c> et 504 <c>gateway.upstream_timeout</c> (erreurs du proxy YARP).
/// </summary>
/// <remarks>
/// Les autres statuts d'erreur sans corps (415, 429, 503 du disjoncteur…) ne sont pas définis par D14 et restent inchangés.
/// </remarks>
public static class StatusCodeProblems
{
    /// <summary>Code stable d'un appel sans authentification valide (401).</summary>
    public const string UnauthenticatedCode = "auth.unauthenticated";

    /// <summary>Code stable d'un appel authentifié mais refusé (403).</summary>
    public const string ForbiddenCode = "auth.forbidden";

    /// <summary>Code stable d'une route inexistante (404 de routage).</summary>
    public const string RouteNotFoundCode = "common.route_not_found";

    /// <summary>Code stable d'une méthode HTTP non prise en charge par la route (405).</summary>
    public const string MethodNotAllowedCode = "common.method_not_allowed";

    /// <summary>Code stable d'un service amont injoignable ou en échec (502, Gateway).</summary>
    public const string UpstreamUnavailableCode = "gateway.upstream_unavailable";

    /// <summary>Code stable d'un service amont qui n'a pas répondu à temps (504, Gateway).</summary>
    public const string UpstreamTimeoutCode = "gateway.upstream_timeout";

    /// <summary>
    /// Crée le problème correspondant à un statut sans corps.
    /// </summary>
    /// <param name="status">Statut HTTP de la réponse.</param>
    /// <param name="correlationId">Identifiant de corrélation, s'il est connu.</param>
    /// <param name="gateway"><c>true</c> à la Gateway : 502 et 504 sont alors traduits (jamais dans un service).</param>
    /// <param name="problem">Problème créé, ou <c>null</c> si le statut n'est pas pris en charge.</param>
    /// <returns><c>true</c> si le statut est pris en charge.</returns>
    public static bool TryCreate(int status, string? correlationId, bool gateway, out ProblemDetails? problem)
    {
        problem = status switch
        {
            StatusCodes.Status401Unauthorized => ProblemDetailsWriter.Create(
                status, UnauthenticatedCode, ErrorCategory.Unauthenticated, "Authentication is required to access this resource.", correlationId),
            StatusCodes.Status403Forbidden => ProblemDetailsWriter.Create(
                status, ForbiddenCode, ErrorCategory.Forbidden, "The authenticated user is not allowed to perform this action.", correlationId),
            StatusCodes.Status404NotFound => ProblemDetailsWriter.Create(
                status, RouteNotFoundCode, ErrorCategory.NotFound, "The requested route does not exist.", correlationId),
            StatusCodes.Status405MethodNotAllowed => ProblemDetailsWriter.Create(
                status, MethodNotAllowedCode, ErrorCategory.InvalidOperation, "The HTTP method is not allowed for this route.", correlationId),
            StatusCodes.Status502BadGateway when gateway => ProblemDetailsWriter.Create(
                status, UpstreamUnavailableCode, ErrorCategory.Internal, "The upstream service is unavailable.", correlationId),
            StatusCodes.Status504GatewayTimeout when gateway => ProblemDetailsWriter.Create(
                status, UpstreamTimeoutCode, ErrorCategory.Internal, "The upstream service did not respond in time.", correlationId),
            _ => null
        };

        return problem is not null;
    }
}

/// <summary>Activation des réponses d'erreur sans corps au format C11 (D14).</summary>
public static class StatusCodeProblemsExtensions
{
    /// <summary>
    /// Ajoute <c>UseStatusCodePages</c> qui écrit un problem+json C11 (voir <see cref="StatusCodeProblems"/>) pour les réponses d'erreur <b>sans corps</b>.
    /// Une réponse qui a déjà un corps (problem+json d'un service, middlewares d'établissement) n'est jamais réécrite : ASP.NET Core n'appelle le gestionnaire
    /// que lorsque ni <c>Content-Type</c> ni <c>Content-Length</c> ne sont renseignés. À placer tôt dans le pipeline, après l'identifiant de corrélation.
    /// </summary>
    /// <param name="app">Pipeline de l'application.</param>
    /// <param name="gateway"><c>true</c> à la Gateway : traduit aussi les 502 et 504 du proxy.</param>
    public static IApplicationBuilder UseProblemDetailsStatusCodePages(this IApplicationBuilder app, bool gateway = false) =>
        app.UseStatusCodePages(context =>
        {
            var http = context.HttpContext;
            var correlationId = http.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) ? value as string : null;
            return StatusCodeProblems.TryCreate(http.Response.StatusCode, correlationId, gateway, out var problem)
                ? ProblemDetailsWriter.WriteAsync(http, problem!)
                : Task.CompletedTask;
        });
}
