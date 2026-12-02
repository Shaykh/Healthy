using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Web;

/// <summary>
/// Convertit une <see cref="Error"/> de domaine en code de statut HTTP et en <see cref="ProblemDetails"/> RFC 7807, pour des réponses d'erreur cohérentes des API.
/// À utiliser dans les contrôleurs : <c>return result.Error.ToObjectResult();</c>
/// Même forme que le middleware global d'exceptions : les clients reçoivent toujours <c>application/problem+json</c>.
/// </summary>
public static class ErrorResultExtensions
{
    /// <summary>
    /// Renvoie un <see cref="ObjectResult"/> avec le code de statut et un corps <see cref="ProblemDetails"/> RFC 7807.
    /// <c>NotFound</c> → 404, <c>Conflict</c> et <c>Duplicate</c> → 409, <c>Validation</c> et <c>InvalidOperation</c> → 400, <c>Internal</c> et autres codes → 500.
    /// Le code de domaine est dans <see cref="ProblemDetails.Extensions"/> (clé <c>"code"</c>) ; <see cref="ProblemDetails.Detail"/> contient le message de l'erreur.
    /// </summary>
    public static ObjectResult ToObjectResult(this Error error)
    {
        var statusCode = error.Code switch
        {
            "NotFound" => 404,
            "Conflict" => 409,
            "Duplicate" => 409,
            "Validation" => 400,
            "InvalidOperation" => 400,
            "Internal" => 500,
            _ => 500
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = GetTitle(statusCode),
            Detail = error.Message
        };
        problemDetails.Extensions["code"] = error.Code;

        var result = new ObjectResult(problemDetails) { StatusCode = statusCode };
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    private static string GetTitle(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        404 => "Not Found",
        409 => "Conflict",
        500 => "Internal Server Error",
        _ => "Error"
    };
}
