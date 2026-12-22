using Healthy.Shared.Testing.Containers;

namespace Healthy.Appointment.IntegrationTests.Infrastructure;

/// <summary>
/// Collection xUnit « Integration » : un conteneur PostgreSQL et un conteneur RabbitMQ partagés par toutes les classes de test ; la plupart des API sont démarrées sans courtier,
/// seuls les tests de messagerie de l'agenda (<c>AgendaBrokerRoundTripTests</c>) passent la chaîne RabbitMQ à la fabrique.
/// </summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<PostgreSqlFixture>, ICollectionFixture<RabbitMqFixture>
{
    /// <summary>Nom de la collection, à reprendre dans <c>[Collection]</c>.</summary>
    public const string Name = "Integration";
}
