using Healthy.Shared.Domain.Common;

namespace Healthy.Shared.Application.Identity;

/// <summary>Erreurs de <see cref="IAccessGuard"/>.</summary>
public static class AccessGuardErrors
{
    /// <summary>
    /// Ressource hors de la portée de l'utilisateur (autre patient, autre établissement…). Catégorie <see cref="ErrorCategory.NotFound"/> : la ressource
    /// n'est pas révélée (HTTP 404). Code stable <c>access.out_of_scope</c>.
    /// </summary>
    public static readonly Error OutOfScope = new("access.out_of_scope", "The resource was not found.", ErrorCategory.NotFound);
}
