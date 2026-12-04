using Healthy.Shared.Infrastructure.Establishments;

namespace Healthy.Gateway.Middleware;

/// <summary>
/// Valide l'établissement actif (en-tête <c>X-Establishment-Id</c>) avant de transmettre la requête aux services (D10, DAT § 3).
/// </summary>
/// <remarks>
/// Quatre cas : en-tête absent → transmis tel quel (aucun établissement actif) ; présent sur une requête anonyme → <b>supprimé</b> (un client non authentifié
/// ne désigne jamais un établissement) ; présent, authentifié, valeur non UUID → <c>400 establishment.invalid_id</c> ; présent et absent du claim
/// <c>establishments</c> (ou claim absent) → <c>403 establishment.not_member</c>. Réponses au format problem+json de la plateforme (C11).
/// Les services revérifient l'appartenance (défense en profondeur). À placer après <c>UseAuthentication</c>.
/// </remarks>
public sealed class EstablishmentHeaderMiddleware(RequestDelegate next)
{
    /// <summary>Applique les règles de D10 puis appelle le middleware suivant, ou répond 400 ou 403.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var (outcome, _) = EstablishmentHeaderResolver.Resolve(context);

        switch (outcome)
        {
            case EstablishmentHeaderOutcome.Anonymous:
                context.Request.Headers.Remove(EstablishmentClaims.HeaderName);
                break;
            case EstablishmentHeaderOutcome.InvalidId or EstablishmentHeaderOutcome.NotMember:
                await EstablishmentHeaderResolver.WriteFailureAsync(context, outcome);
                return;
        }

        await next(context);
    }
}

/// <summary>Activation de <see cref="EstablishmentHeaderMiddleware"/> dans le pipeline de la Gateway.</summary>
public static class EstablishmentHeaderMiddlewareExtensions
{
    /// <summary>Ajoute <see cref="EstablishmentHeaderMiddleware"/> ; à placer après l'authentification.</summary>
    public static IApplicationBuilder UseEstablishmentHeader(this IApplicationBuilder app) =>
        app.UseMiddleware<EstablishmentHeaderMiddleware>();
}
