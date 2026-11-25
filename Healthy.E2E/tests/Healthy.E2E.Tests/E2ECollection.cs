using Xunit;

// Les tests E2E partagent une pile unique et certains l'arrêtent ou la mettent en pause (backend arrêté, backend lent) :
// aucune exécution en parallèle, sinon un test voisin observerait un backend indisponible.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Healthy.E2E.Tests;

/// <summary>Collection unique des tests E2E : une seule <see cref="GatewayE2EFixture"/> (un seul jeton) pour toute l'exécution.</summary>
[CollectionDefinition(Name)]
public sealed class E2ECollection : ICollectionFixture<GatewayE2EFixture>
{
    /// <summary>Nom de la collection.</summary>
    public const string Name = "E2E";
}
