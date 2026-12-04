using System.Text.Json;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Healthy.Shared.Infrastructure.Middleware;

/// <summary>
/// Construit et écrit les réponses d'erreur au format problem+json de la plateforme (guide de conception § A.5, décision C11) :
/// <c>type</c> = <c>https://healthy.ci/problems/&lt;code&gt;</c>, extensions <c>code</c> (code stable), <c>category</c> (catégorie) et <c>correlationId</c>.
/// Partagé par les services, leurs middlewares et la Gateway.
/// </summary>
public static class ProblemDetailsWriter
{
    /// <summary>Préfixe de l'URI de <c>type</c> ; le code stable de l'erreur le complète.</summary>
    public const string TypeBaseUri = "https://healthy.ci/problems/";

    /// <summary>Message générique renvoyé à la place du message d'origine d'une erreur interne.</summary>
    public const string InternalErrorDetail = "An unexpected error occurred. Please try again later.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Retourne l'URI de <c>type</c> d'un code stable (<c>https://healthy.ci/problems/&lt;code&gt;</c>).</summary>
    public static string TypeFor(string code) => TypeBaseUri + code;

    /// <summary>Crée un <see cref="ProblemDetails"/> au format de la plateforme.</summary>
    /// <param name="status">Statut HTTP.</param>
    /// <param name="code">Code stable <c>&lt;domaine&gt;.&lt;raison&gt;</c>.</param>
    /// <param name="category">Catégorie de l'erreur.</param>
    /// <param name="detail">Message destiné au client (jamais un message d'exception interne).</param>
    /// <param name="correlationId">Identifiant de corrélation, s'il est connu.</param>
    /// <param name="title">Titre ; à défaut, la formule standard du statut.</param>
    public static ProblemDetails Create(int status, string code, ErrorCategory category, string detail, string? correlationId = null, string? title = null)
    {
        var problem = new ProblemDetails
        {
            Type = TypeFor(code),
            Title = title ?? ReasonPhrases.GetReasonPhrase(status),
            Status = status,
            Detail = detail
        };
        problem.Extensions["code"] = code;
        problem.Extensions["category"] = category.ToString();
        if (correlationId is not null)
            problem.Extensions["correlationId"] = correlationId;
        return problem;
    }

    /// <summary>Écrit le problème dans la réponse (<c>application/problem+json</c>, statut du problème).</summary>
    public static Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return context.Response.WriteAsync(JsonSerializer.Serialize(problem, JsonOptions));
    }
}
