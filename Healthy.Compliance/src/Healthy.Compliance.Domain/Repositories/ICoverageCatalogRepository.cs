using Healthy.Compliance.Domain.Entities;

namespace Healthy.Compliance.Domain.Repositories;

/// <summary>Accès aux versions du catalogue de couverture CMU (ajout seul : une version n'est jamais modifiée).</summary>
public interface ICoverageCatalogRepository
{
    /// <summary>Version en vigueur (la plus récemment importée), ou <see langword="null"/> si rien n'est importé.</summary>
    Task<CoverageCatalogVersion?> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>Toutes les versions, de la plus récente à la plus ancienne.</summary>
    Task<IReadOnlyList<CoverageCatalogVersion>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute une version ; la validation de la transaction est faite par l'unité de travail.</summary>
    Task AddAsync(CoverageCatalogVersion version, CancellationToken cancellationToken = default);
}
