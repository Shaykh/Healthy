using Healthy.Shared.Domain.Events;

namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Gestionnaire d'un événement de domaine. Les gestionnaires sont appelés séquentiellement par le dispatcher
/// d'événements de domaine ; ils écrivent dans l'outbox, jamais directement sur le bus de messages.
/// </summary>
/// <typeparam name="TEvent">Type de l'événement de domaine.</typeparam>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    /// <summary>Traite l'événement de domaine.</summary>
    /// <param name="domainEvent">Événement à traiter.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
