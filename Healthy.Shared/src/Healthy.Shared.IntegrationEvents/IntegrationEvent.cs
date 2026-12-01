namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Classe de base de tous les événements d'intégration.
/// Les événements d'intégration servent à la communication entre services, par l'intermédiaire de files de messages.
/// </summary>
public abstract record IntegrationEvent
{
    /// <summary>Identifiant de l'événement, généré à la construction ; stable d'une republication à l'autre par l'outbox, il sert de clé d'idempotence métier aux consommateurs sans clé naturelle.</summary>
    public Guid EventId { get; init; } = Guid.NewGuid();
    /// <summary>Date et heure (UTC) de l'événement.</summary>
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
}
