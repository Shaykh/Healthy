using Healthy.Shared.Testing.Containers;

namespace Healthy.Staff.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL et un conteneur RabbitMQ partagés par toutes les classes de test ; les tests d'API historiques
/// démarrent l'API sans courtier, les tests de consommateurs (itération 12) utilisent le courtier.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>, ICollectionFixture<RabbitMqFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
