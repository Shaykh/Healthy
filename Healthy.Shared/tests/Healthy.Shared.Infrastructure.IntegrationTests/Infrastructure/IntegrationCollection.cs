using Healthy.Shared.Testing.Containers;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL, un conteneur RabbitMQ et un conteneur Redis, un conteneur PostgreSQL + PostGIS et un conteneur MinIO partagés par toutes les classes de test.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>, ICollectionFixture<RabbitMqFixture>, ICollectionFixture<RedisFixture>, ICollectionFixture<PostGisFixture>, ICollectionFixture<MinioFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
