using Healthy.Shared.Testing.Containers;

namespace Healthy.Payment.IntegrationTests.Infrastructure;

/// <summary>Collection « Integration » : un conteneur PostgreSQL partagé ; l'API est démarrée sans courtier.</summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "Integration";
}
