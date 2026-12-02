using Healthy.Shared.Domain.Events;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Répartiteur des événements de domaine.
/// </summary>
public interface IDomainEventDispatcher
{
    /// <summary>
    /// Répartit un événement de domaine vers ses handlers.
    /// </summary>
    Task DispatchAsync<T>(T domainEvent, CancellationToken cancellationToken = default) where T : IDomainEvent;

    /// <summary>
    /// Répartit plusieurs événements de domaine vers leurs handlers.
    /// </summary>
    Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
