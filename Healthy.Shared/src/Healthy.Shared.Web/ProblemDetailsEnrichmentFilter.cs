using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Healthy.Shared.Web;

/// <summary>
/// Filtre de résultat appliqué à toutes les actions des API : complète les réponses <see cref="ProblemDetails"/> au format de la plateforme (C11).
/// Ajoute l'extension <c>correlationId</c>, journalise le message d'origine des erreurs internes (qui ne sort pas de l'API) et donne un code
/// stable (<c>common.validation</c>), une catégorie et un <c>type</c> aux erreurs de liaison de modèle (<see cref="ValidationProblemDetails"/>), en conservant leur extension <c>errors</c>.
/// </summary>
public sealed class ProblemDetailsEnrichmentFilter : IAlwaysRunResultFilter
{
    private const string ValidationCode = "common.validation";

    /// <inheritdoc />
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not ObjectResult { Value: ProblemDetails problem })
            return;

        var services = context.HttpContext.RequestServices;
        var correlationId = services.GetService<ICorrelationIdAccessor>()?.GetCorrelationId();

        if (problem is ValidationProblemDetails && !problem.Extensions.ContainsKey("code"))
        {
            problem.Type = ProblemDetailsWriter.TypeFor(ValidationCode);
            problem.Extensions["code"] = ValidationCode;
            problem.Extensions["category"] = ErrorCategory.Validation.ToString();
        }

        if (correlationId is not null && !problem.Extensions.ContainsKey("correlationId"))
            problem.Extensions["correlationId"] = correlationId;

        if (ErrorResultExtensions.TryTakeInternalMessage(problem, out var internalMessage))
        {
            var logger = services.GetService<ILoggerFactory>()?.CreateLogger<ProblemDetailsEnrichmentFilter>();
            logger?.LogError("Internal error returned to the client (code {Code}, correlation {CorrelationId}): {Message}",
                problem.Extensions.TryGetValue("code", out var code) ? code : Error.InternalCode, correlationId, internalMessage);
        }
    }

    /// <inheritdoc />
    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
