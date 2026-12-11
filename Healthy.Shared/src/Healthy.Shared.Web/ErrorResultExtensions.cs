using System.Runtime.CompilerServices;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Web;

/// <summary>
/// Convertit une <see cref="Error"/> de domaine en code de statut HTTP et en <see cref="ProblemDetails"/> RFC 7807 au format de la plateforme (C11),
/// pour des réponses d'erreur cohérentes des API.
/// À utiliser dans les contrôleurs : <c>return result.Error.ToObjectResult();</c>
/// Même forme que le middleware global d'exceptions : les clients reçoivent toujours <c>application/problem+json</c>.
/// </summary>
public static class ErrorResultExtensions
{
    /// <summary>
    /// Messages d'origine des erreurs internes, conservés à part : ils ne sortent jamais dans la réponse, le filtre
    /// <see cref="ProblemDetailsEnrichmentFilter"/> les journalise avec l'identifiant de corrélation.
    /// </summary>
    private static readonly ConditionalWeakTable<ProblemDetails, string> InternalMessages = new();

    /// <summary>
    /// Renvoie un <see cref="ObjectResult"/> avec le code de statut et un corps <see cref="ProblemDetails"/> RFC 7807.
    /// Statut par <see cref="Error.Category"/> : <c>NotFound</c> → 404, <c>Conflict</c> et <c>Duplicate</c> → 409, <c>Validation</c> et <c>InvalidOperation</c> → 400, <c>Unauthenticated</c> → 401, <c>Forbidden</c> → 403, <c>Internal</c> → 500.
    /// Le corps porte <c>type</c> (<c>https://healthy.ci/problems/&lt;code&gt;</c>), les extensions <c>code</c> (code stable) et <c>category</c> ;
    /// <c>correlationId</c> est ajouté à l'exécution par <see cref="ProblemDetailsEnrichmentFilter"/> ; les <see cref="Error.Extensions"/> suivent,
    /// sauf pour une erreur interne.
    /// <see cref="ProblemDetails.Detail"/> contient le message de l'erreur, sauf pour la catégorie <c>Internal</c> : un message générique est renvoyé
    /// et le message d'origine est journalisé.
    /// </summary>
    public static ObjectResult ToObjectResult(this Error error)
    {
        var statusCode = error.Category switch
        {
            ErrorCategory.NotFound => 404,
            ErrorCategory.Conflict => 409,
            ErrorCategory.Duplicate => 409,
            ErrorCategory.Validation => 400,
            ErrorCategory.InvalidOperation => 400,
            ErrorCategory.Forbidden => 403,
            ErrorCategory.Unauthenticated => 401,
            _ => 500
        };

        var isInternal = statusCode == 500;
        var problemDetails = ProblemDetailsWriter.Create(
            statusCode,
            error.Code,
            error.Category,
            isInternal ? ProblemDetailsWriter.InternalErrorDetail : error.Message,
            title: GetTitle(statusCode));

        if (isInternal)
            InternalMessages.AddOrUpdate(problemDetails, error.Message);
        else
        {
            // Les extensions de l'erreur ne remplacent jamais un membre du format (code, category, correlationId).
            foreach (var (name, value) in error.Extensions)
                problemDetails.Extensions.TryAdd(name, value);
        }

        var result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    /// <summary>Récupère (et oublie) le message d'origine d'une erreur interne, pour le journaliser.</summary>
    internal static bool TryTakeInternalMessage(ProblemDetails problemDetails, out string? message)
    {
        if (InternalMessages.TryGetValue(problemDetails, out message))
        {
            InternalMessages.Remove(problemDetails);
            return true;
        }

        return false;
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        409 => "Conflict",
        500 => "Internal Server Error",
        _ => "Error"
    };
}
