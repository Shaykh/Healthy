// Types écrits uniquement pour prouver que la règle 9.M.1 (événement d'intégration classifié) détecte une violation (itération 09, Task 9).
// Cette assembly de tests n'est jamais passée à la règle appliquée aux vrais services.

using Healthy.Shared.IntegrationEvents;

namespace Healthy.Shared.ArchitectureTests.Faulty.Events
{
    /// <summary>Événement fautif : aucun attribut <see cref="EventClassificationAttribute"/>.</summary>
    public sealed record UnclassifiedFaultyEvent : IntegrationEvent;

    /// <summary>Événement conforme : classifié.</summary>
    [EventClassification(DataClassification.Internal)]
    public sealed record ClassifiedCleanEvent : IntegrationEvent;
}
