namespace Healthy.Shared.Domain.Events;

/// <summary>
/// Interface marqueur des événements de domaine.
/// </summary>
public interface IDomainEvent
{
    /// <summary>Date et heure (UTC) auxquelles l'événement de domaine s'est produit.</summary>
    DateTime OccurredOn { get; }
}
