using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Indique qu'un DbContext porte la table d'idempotence des messages traités.
/// À implémenter sur le DbContext du service, avec <see cref="ProcessedIntegrationMessage"/> ajouté au modèle, pour obtenir
/// une idempotence durable, partagée entre les redémarrages du consommateur et entre les instances.
/// </summary>
public interface IProcessedMessageStoreDbContext
{
    /// <summary>Messages d'intégration en cours de traitement ou traités (idempotence durable).</summary>
    DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; }
}
