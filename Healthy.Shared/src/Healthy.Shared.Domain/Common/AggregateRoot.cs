using Healthy.Shared.Domain.Events;

namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Classe de base des racines d'agrégat, qui peuvent lever des événements de domaine.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <summary>
    /// Obtient les événements de domaine levés mais pas encore validés.
    /// </summary>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>Initialise une racine d'agrégat avec un nouvel identifiant.</summary>
    protected AggregateRoot()
    {
    }

    /// <summary>Initialise une racine d'agrégat avec l'identifiant donné.</summary>
    /// <param name="id">Identifiant de l'agrégat.</param>
    protected AggregateRoot(Guid id) : base(id)
    {
    }

    /// <summary>
    /// Ajoute un événement de domaine à l'agrégat.
    /// </summary>
    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    /// <summary>
    /// Supprime tous les événements de domaine. Normalement appelée une fois les événements publiés.
    /// </summary>
    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }
}
