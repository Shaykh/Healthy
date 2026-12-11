namespace Healthy.Directory.Domain.Repositories;

/// <summary>Accès aux référentiels transverses.</summary>
public interface IReferentialRepository
{
    /// <summary>Entrées d'un genre, par libellé ; les entrées désactivées seulement si <paramref name="includeInactive"/>.</summary>
    Task<IReadOnlyList<ReferentialEntry>> ListAsync(string kind, bool includeInactive, CancellationToken cancellationToken = default);

    /// <summary>Entrée par genre et code, ou <see langword="null"/>.</summary>
    Task<ReferentialEntry?> GetAsync(string kind, string code, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une entrée.</summary>
    Task AddAsync(ReferentialEntry entry, CancellationToken cancellationToken = default);
}
