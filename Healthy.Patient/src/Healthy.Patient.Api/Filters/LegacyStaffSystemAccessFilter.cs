using Healthy.Patient.Application.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Healthy.Patient.Api.Filters;

/// <summary>
/// Ouvre l'accès système à <c>Patients</c> (motif <see cref="PatientSystemReason.LegacyStaffRoutes"/>) pour la durée d'une action des routes héritées <c>/api/patients</c>, réservées au
/// personnel (réception et au-dessus, vérifié par l'autorisation <b>avant</b> ce filtre) : ces routes gèrent la file des patients de l'établissement sans contexte patient. La portée est
/// refermée à la fin de l'action ; aucune route <c>/patients/me</c> n'utilise ce filtre (test d'architecture).
/// </summary>
public sealed class LegacyStaffSystemAccessFilter(IPatientSystemAccess systemAccess) : IAsyncActionFilter
{
    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        using var systemScope = systemAccess.Begin(PatientSystemReason.LegacyStaffRoutes);
        await next();
    }
}
