using Healthy.Shared.Testing.Containers;

namespace Healthy.Appointment.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL partagé par toutes les classes de test ; les API sont démarrées sans courtier (aucun conteneur RabbitMQ).
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
