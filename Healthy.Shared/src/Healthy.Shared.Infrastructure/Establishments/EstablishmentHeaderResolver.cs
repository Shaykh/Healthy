using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Shared.Infrastructure.Establishments;

/// <summary>Résultat de l'examen de l'en-tête <c>X-Establishment-Id</c> d'une requête (D10).</summary>
public enum EstablishmentHeaderOutcome
{
    /// <summary>En-tête absent : aucun établissement actif.</summary>
    Absent,

    /// <summary>En-tête présent sur une requête anonyme : à ignorer ou à supprimer, jamais à croire.</summary>
    Anonymous,

    /// <summary>Requête authentifiée dont l'en-tête n'est pas un UUID unique : <c>400 establishment.invalid_id</c>.</summary>
    InvalidId,

    /// <summary>Requête authentifiée dont l'établissement est absent du claim <c>establishments</c> : <c>403 establishment.not_member</c>.</summary>
    NotMember,

    /// <summary>Requête authentifiée, établissement valide dont l'utilisateur est membre.</summary>
    Member
}

/// <summary>
/// Règles D10 de validation de l'en-tête de l'établissement actif, communes à la Gateway et aux services (défense en profondeur) :
/// absent → aucun établissement ; présent et anonyme → ignoré ; présent, authentifié, non UUID → <c>400 establishment.invalid_id</c> ;
/// absent du claim <c>establishments</c> (ou claim absent) → <c>403 establishment.not_member</c>.
/// </summary>
public static class EstablishmentHeaderResolver
{
    /// <summary>Code de l'erreur d'un en-tête qui n'est pas un UUID.</summary>
    public const string InvalidIdCode = "establishment.invalid_id";

    /// <summary>Code de l'erreur d'un établissement dont l'utilisateur n'est pas membre.</summary>
    public const string NotMemberCode = "establishment.not_member";

    /// <summary>Examine l'en-tête de la requête et le claim <c>establishments</c> de l'utilisateur.</summary>
    /// <returns>Le résultat et, pour <see cref="EstablishmentHeaderOutcome.Member"/>, l'établissement actif.</returns>
    public static (EstablishmentHeaderOutcome Outcome, Guid? EstablishmentId) Resolve(HttpContext context)
    {
        var header = context.Request.Headers[EstablishmentClaims.HeaderName];
        if (header.Count == 0)
            return (EstablishmentHeaderOutcome.Absent, null);

        if (context.User.Identity?.IsAuthenticated != true)
            return (EstablishmentHeaderOutcome.Anonymous, null);

        if (header.Count > 1 || !Guid.TryParse(header[0], out var establishmentId))
            return (EstablishmentHeaderOutcome.InvalidId, null);

        return EstablishmentClaims.IsMember(context.User, establishmentId)
            ? (EstablishmentHeaderOutcome.Member, establishmentId)
            : (EstablishmentHeaderOutcome.NotMember, null);
    }

    /// <summary>Écrit la réponse problem+json (C11) d'un échec <see cref="EstablishmentHeaderOutcome.InvalidId"/> (400) ou <see cref="EstablishmentHeaderOutcome.NotMember"/> (403).</summary>
    public static Task WriteFailureAsync(HttpContext context, EstablishmentHeaderOutcome outcome)
    {
        var correlationId = context.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) ? value as string : null;
        ProblemDetails problem = outcome switch
        {
            EstablishmentHeaderOutcome.InvalidId => ProblemDetailsWriter.Create(
                StatusCodes.Status400BadRequest, InvalidIdCode, ErrorCategory.Validation,
                $"The {EstablishmentClaims.HeaderName} header must contain a single valid UUID.", correlationId),
            EstablishmentHeaderOutcome.NotMember => ProblemDetailsWriter.Create(
                StatusCodes.Status403Forbidden, NotMemberCode, ErrorCategory.Forbidden,
                "The user is not a member of the requested establishment.", correlationId),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Only failures can be written.")
        };

        return ProblemDetailsWriter.WriteAsync(context, problem);
    }
}
