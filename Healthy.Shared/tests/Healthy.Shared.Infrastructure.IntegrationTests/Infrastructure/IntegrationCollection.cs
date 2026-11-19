using Healthy.Shared.Testing.Containers;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL et un conteneur RabbitMQ partagés par toutes les classes de test.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>, ICollectionFixture<RabbitMqFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
