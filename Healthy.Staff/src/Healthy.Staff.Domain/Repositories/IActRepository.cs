namespace Healthy.Staff.Domain.Repositories;

/// <summary>Accès aux actes de l'établissement actif (RLS et filtre EF : l'appelant positionne le contexte d'établissement).</summary>
public interface IActRepository
{
    /// <summary>Acte du contexte actif, ou <see langword="null"/>.</summary>
    Task<Act?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Actes de l'établissement actif, par libellé.</summary>
    Task<IReadOnlyList<Act>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute un acte.</summary>
    Task AddAsync(Act act, CancellationToken cancellationToken = default);
}
