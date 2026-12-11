using Healthy.Shared.Testing.Containers;

namespace Healthy.Compliance.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : conteneurs PostgreSQL, RabbitMQ et MinIO partagés par toutes les classes de test.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>, ICollectionFixture<RabbitMqFixture>, ICollectionFixture<MinioFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
