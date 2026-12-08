// Types écrits uniquement pour prouver que la règle AuthorizationRules détecte une violation (itération 11, Task 6).
// Cette assembly de tests n'est jamais passée aux règles appliquées aux vrais services.
#pragma warning disable CS9113 // Paramètre non lu : seule la dépendance compte pour la règle.

using Healthy.Shared.Application.Identity;

namespace Healthy.Shared.ArchitectureTests.Faulty.AccessGuard.Application
{
    /// <summary>Gestionnaire conforme : couche Application, nom suffixé <c>Handler</c>.</summary>
    public sealed class GetThingQueryHandler(IAccessGuard guard);

    /// <summary>Type fautif : couche Application mais pas un gestionnaire.</summary>
    public sealed class ThingHelper(IAccessGuard guard);
}

namespace Healthy.Shared.ArchitectureTests.Faulty.AccessGuard.Api
{
    /// <summary>Type fautif : un contrôleur ne doit pas contrôler l'ABAC lui-même.</summary>
    public sealed class ThingsController(IAccessGuard guard);

    /// <summary>Type conforme : n'utilise pas <see cref="IAccessGuard"/>.</summary>
    public sealed class CleanController;
}
