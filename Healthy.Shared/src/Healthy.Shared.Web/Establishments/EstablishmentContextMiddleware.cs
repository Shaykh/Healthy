using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Microsoft.AspNetCore.Http;

namespace Healthy.Shared.Web.Establishments;

/// <summary>
/// Résout l'établissement actif d'une requête (D10, côté service : défense en profondeur, la Gateway applique les mêmes règles) et positionne le
/// contexte (<see cref="IEstablishmentContextAccessor"/>) pour la durée de la requête. À placer après l'authentification.
/// </summary>
/// <remarks>
/// Règles (<see cref="EstablishmentHeaderResolver"/>) : en-tête <c>X-Establishment-Id</c> absent → aucun établissement actif ; présent sur une requête
/// anonyme → ignoré (l'autorisation refusera la requête si la route l'exige) ; présent, authentifié, valeur non UUID → <c>400 establishment.invalid_id</c> ;
/// absent du claim <c>establishments</c> (ou claim absent) → <c>403 establishment.not_member</c>. Le claim <c>patient_id</c>, s'il est présent, alimente
/// la portée patient. Réponses au format problem+json de la plateforme (C11).
/// </remarks>
public sealed class EstablishmentContextMiddleware(RequestDelegate next)
{
    /// <summary>Résout le contexte puis appelle le middleware suivant, ou répond 400 ou 403.</summary>
    public async Task InvokeAsync(HttpContext context, IEstablishmentContextAccessor accessor)
    {
        var (outcome, establishmentId) = EstablishmentHeaderResolver.Resolve(context);
        if (outcome is EstablishmentHeaderOutcome.InvalidId or EstablishmentHeaderOutcome.NotMember)
        {
            await EstablishmentHeaderResolver.WriteFailureAsync(context, outcome);
            return;
        }

        var isAuthenticated = context.User.Identity?.IsAuthenticated == true;
        var patientId = isAuthenticated ? EstablishmentClaims.GetPatientId(context.User) : null;

        using (accessor.Use(establishmentId, patientId))
        {
            await next(context);
        }
    }
}
