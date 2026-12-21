namespace Healthy.Directory.Domain;

/// <summary>
/// Établissements conventionnés du catalogue de couverture CMU en vigueur, projection de <c>compliance.coverage-catalog-imported</c> (itération 14, D9) : une seule ligne
/// (<see cref="SingletonId"/>). Source de la colonne <c>accepts_cmu</c> de la recherche. Identifiants seulement ; table publique hors RLS.
/// </summary>
public sealed class CoverageCatalogState
{
    /// <summary>Clé de l'unique ligne.</summary>
    public const int SingletonId = 1;

    private CoverageCatalogState()
    {
    }

    /// <summary>Clé fixe.</summary>
    public int Id { get; private set; } = SingletonId;

    /// <summary>Version du catalogue en vigueur.</summary>
    public Guid VersionId { get; private set; }

    /// <summary>Instant de l'import (UTC), qui sert à ignorer un événement plus ancien.</summary>
    public DateTime ImportedAt { get; private set; }

    /// <summary>Établissements conventionnés.</summary>
    public Guid[] ConventionedEstablishmentIds { get; private set; } = [];

    /// <summary>Crée l'état initial.</summary>
    public static CoverageCatalogState Create(Guid versionId, DateTime importedAt, IEnumerable<Guid> establishmentIds) =>
        new() { VersionId = versionId, ImportedAt = importedAt, ConventionedEstablishmentIds = establishmentIds.Distinct().ToArray() };

    /// <summary>Remplace le catalogue ; une version plus ancienne que celle en vigueur est ignorée.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(Guid versionId, DateTime importedAt, IEnumerable<Guid> establishmentIds)
    {
        if (importedAt < ImportedAt)
            return false;

        VersionId = versionId;
        ImportedAt = importedAt;
        ConventionedEstablishmentIds = establishmentIds.Distinct().ToArray();
        return true;
    }
}
