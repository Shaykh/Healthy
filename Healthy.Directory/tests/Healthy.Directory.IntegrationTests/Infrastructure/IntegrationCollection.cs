using Healthy.Shared.Testing.Containers;

namespace Healthy.Directory.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL + PostGIS (image du compose, rôles <c>healthy_app</c>, <c>healthy_migrator</c> et
/// <c>healthy_directory_system</c>) et un conteneur RabbitMQ partagés par toutes les classes de test.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostGisFixture>, ICollectionFixture<RabbitMqFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
